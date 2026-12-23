using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace pepperspray.SharedServices
{
  /// <summary>
  /// Resolves the legacy UnityEngine reference emitted by ThreeDXChat.Networking.
  /// The original binary reports AssemblyVersion 0.0.0.0 while its consumer
  /// requests 1.0.0.0. Only the app-local, repository-provided DLL is eligible.
  /// </summary>
  public static class LegacyAssemblyResolver
  {
    private static readonly object Sync = new object();
    private static bool _configured;

    public static void Configure()
    {
      lock (Sync)
      {
        if (_configured)
        {
          return;
        }

        AssemblyLoadContext.Default.Resolving += Resolve;
        _configured = true;
      }
    }

    private static Assembly Resolve(AssemblyLoadContext context, AssemblyName requested)
    {
      if (!string.Equals(requested.Name, "UnityEngine", StringComparison.Ordinal))
      {
        return null;
      }

      var assemblyPath = Path.Combine(AppContext.BaseDirectory, "UnityEngine.dll");
      if (!File.Exists(assemblyPath))
      {
        throw new FileNotFoundException(
          "The legacy UnityEngine dependency was requested, but the app-local UnityEngine.dll was not found.",
          assemblyPath);
      }

      return context.LoadFromAssemblyPath(assemblyPath);
    }
  }
}
