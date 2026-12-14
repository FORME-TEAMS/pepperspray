using System.Reflection;
using System.Runtime.Loader;
using Mono.Cecil;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAIL: " + message);

    Console.WriteLine("PASS: " + message);
}

var root = AppContext.BaseDirectory;
var unityPath = Path.Combine(root, "UnityEngine.dll");
var networkingPath = Path.Combine(root, "ThreeDXChat.Networking.dll");
Check(File.Exists(unityPath), "UnityEngine.dll copied to test output");
Check(File.Exists(networkingPath), "ThreeDXChat.Networking.dll copied to test output");

var unityIdentity = AssemblyName.GetAssemblyName(unityPath);
using (var networking = ModuleDefinition.ReadModule(networkingPath))
{
    var unityReference = networking.AssemblyReferences.Single(
        reference => reference.Name == "UnityEngine");

    Console.WriteLine($"UnityEngine binary identity: {unityIdentity.FullName}");
    Console.WriteLine($"Networking UnityEngine reference: {unityReference.FullName}");

    Check(unityIdentity.Name == unityReference.Name,
        "legacy dependency simple names match");
}

var baselineDirectory = Path.Combine(Path.GetTempPath(), "Pepperspray.LegacyAssemblyTest", Guid.NewGuid().ToString("N"), "baseline");
Directory.CreateDirectory(baselineDirectory);
File.Copy(unityPath, Path.Combine(baselineDirectory, "UnityEngine.dll"));
File.Copy(networkingPath, Path.Combine(baselineDirectory, "ThreeDXChat.Networking.dll"));

var baseline = TrySerializeRoundTrip(baselineDirectory);
if (baseline.Success)
{
    Console.WriteLine("PASS: unmodified legacy assemblies serialize and deserialize a NodeServerEvent.");
    Console.WriteLine("RESULT: PASS — no assembly-reference compatibility patch is required.");
    return 0;
}

Console.WriteLine($"Baseline load/serialization failed: {baseline.ErrorType}: {baseline.ErrorMessage}");
if (baseline.ErrorType is not ("FileNotFoundException" or "FileLoadException"))
{
    throw new InvalidOperationException(
        "Baseline failed for a reason other than assembly binding; refusing to alter metadata.");
}

var patchedDirectory = Path.Combine(Path.GetDirectoryName(baselineDirectory)!, "reference-aligned");
Directory.CreateDirectory(patchedDirectory);
File.Copy(unityPath, Path.Combine(patchedDirectory, "UnityEngine.dll"));

var patchedNetworkingPath = Path.Combine(patchedDirectory, "ThreeDXChat.Networking.dll");
using (var assembly = AssemblyDefinition.ReadAssembly(networkingPath))
{
    var unityReference = assembly.MainModule.AssemblyReferences.Single(
        reference => reference.Name == "UnityEngine");

    var originalVersion = unityReference.Version;
    unityReference.Version = unityIdentity.Version;

    assembly.Write(patchedNetworkingPath);
    Console.WriteLine(
        $"Temporary test copy only: changed Networking's UnityEngine AssemblyRef {originalVersion} -> {unityReference.Version}.");
}

var patched = TrySerializeRoundTrip(patchedDirectory);
if (!patched.Success)
{
    throw new InvalidOperationException(
        $"Reference-aligned test copy still failed: {patched.ErrorType}: {patched.ErrorMessage}");
}

Check(patched.Success, "reference-aligned test copy serializes and deserializes NodeServerEvent");
Console.WriteLine("NOTE: only the temporary test copy of ThreeDXChat.Networking.dll was changed.");
Console.WriteLine("NOTE: no production binary, source DLL or protocol message definition was modified.");
Console.WriteLine("RESULT: PASS — the isolated compatibility experiment succeeded; production fix still requires review.");
return 0;

static (bool Success, string ErrorType, string ErrorMessage) TrySerializeRoundTrip(string directory)
{
    var context = new LegacyAssemblyLoadContext(directory);
    try
    {
        var networkingPath = Path.Combine(directory, "ThreeDXChat.Networking.dll");
        var networking = context.LoadFromAssemblyPath(networkingPath);

        var eventType = networking.GetType(
            "ThreeDXChat.Networking.NodeNet.NodeServerEvent",
            throwOnError: true)!;

        var eventObject = Activator.CreateInstance(eventType, nonPublic: true)
            ?? throw new InvalidOperationException("Could not construct NodeServerEvent.");

        SetMember(eventObject, "name", "compatibility-probe");
        SetMember(eventObject, "data", new List<object> { "payload-probe" });

        var extenderType = networking.GetType(
            "ThreeDXChat.Networking.BinarySerialization.BinaryExtender",
            throwOnError: true)!;

        var writeMethod = extenderType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Single(method =>
            {
                if (method.Name != "WriteObject") return false;
                var parameters = method.GetParameters();
                return parameters.Length == 2
                    && parameters[0].ParameterType == typeof(BinaryWriter)
                    && parameters[1].ParameterType == typeof(object);
            });

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            writeMethod.Invoke(null, new object[] { writer, eventObject });

        stream.Position = 0;
        var readMethod = extenderType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Single(method =>
            {
                if (method.Name != "ReadObject") return false;
                var parameters = method.GetParameters();
                return parameters.Length == 1 && parameters[0].ParameterType == typeof(BinaryReader);
            });

        object? roundTripped;
        using (var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            roundTripped = readMethod.Invoke(null, new object[] { reader });

        Check(roundTripped is not null, "BinarySerialization returned a deserialized object");
        Check(roundTripped!.GetType().FullName == eventType.FullName,
            "deserialized object retains the legacy NodeServerEvent type");

        var name = GetMember(roundTripped, "name") as string;
        Check(name == "compatibility-probe", "legacy event name round-trips unchanged");

        var data = GetMember(roundTripped, "data");
        Check(data is not null, "legacy event payload round-trips");
        return (true, "", "");
    }
    catch (Exception exception)
    {
        var root = exception;
        while (root is TargetInvocationException { InnerException: not null } invocation)
            root = invocation.InnerException;

        return (false, root.GetType().Name, root.Message);
    }
    finally
    {
        context.Unload();
    }
}

static void SetMember(object target, string name, object value)
{
    var type = target.GetType();
    var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    if (field is not null)
    {
        field.SetValue(target, value);
        return;
    }

    var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    if (property?.CanWrite == true)
    {
        property.SetValue(target, value);
        return;
    }

    throw new MissingMemberException(type.FullName, name);
}

static object? GetMember(object target, string name)
{
    var type = target.GetType();
    var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    if (field is not null) return field.GetValue(target);

    var property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    return property?.GetValue(target);
}

sealed class LegacyAssemblyLoadContext(string directory) : AssemblyLoadContext(isCollectible: true)
{
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        var candidate = Path.Combine(directory, assemblyName.Name + ".dll");
        return File.Exists(candidate) ? LoadFromAssemblyPath(candidate) : null;
    }
}
