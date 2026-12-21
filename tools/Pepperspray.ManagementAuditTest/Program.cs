using System.Text.Json;
using pepperspray.Management;

static void Check(bool condition, string name)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + name);
    }

    Console.WriteLine("PASS: " + name);
}

var originalDirectory = Environment.CurrentDirectory;
var temporaryDirectory = Path.Combine(Path.GetTempPath(), "pepperspray-audit-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temporaryDirectory);

try
{
    Environment.CurrentDirectory = temporaryDirectory;

    ManagementAuditLog.Record("audit.first", 1, "first entry", "applied");
    var initial = (JsonElement[])ManagementAuditLog.ReadRecent(10);
    Check(initial.Length == 1 && initial[0].GetProperty("action").GetString() == "audit.first",
        "active audit file returns valid JSONL entries");

    var auditPath = Path.Combine("peppersprayData", "management", "audit.jsonl");
    Directory.CreateDirectory(Path.GetDirectoryName(auditPath)!);

    // Force the production rotation path without creating database dependencies.
    File.AppendAllText(auditPath, Environment.NewLine + new string('x', 10 * 1024 * 1024));
    ManagementAuditLog.Record("audit.after-rotation", 2, "second entry", "applied");

    Check(File.Exists(auditPath + ".1"), "oversized active log rotates to backup .1");
    var afterRotation = (JsonElement[])ManagementAuditLog.ReadRecent(10);
    Check(afterRotation.Any(item => item.GetProperty("action").GetString() == "audit.first"),
        "viewer includes records from rotated backup");
    Check(afterRotation.Any(item => item.GetProperty("action").GetString() == "audit.after-rotation"),
        "viewer includes records from active file after rotation");

    var latestOnly = (JsonElement[])ManagementAuditLog.ReadRecent(1);
    Check(latestOnly.Length == 1 &&
          latestOnly[0].GetProperty("action").GetString() == "audit.after-rotation",
        "requested limit returns globally newest entry across active and rotated files");

    File.Delete(auditPath);
    var backupOnly = (JsonElement[])ManagementAuditLog.ReadRecent(10);
    Check(backupOnly.Any(item => item.GetProperty("action").GetString() == "audit.first"),
        "viewer still reads retained backups when active file is absent");

    Console.WriteLine("RESULT: PASS — management audit reader and rotation harness scenarios completed.");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine("FAIL: " + exception.GetType().Name + ": " + exception.Message);
    return 1;
}
finally
{
    Environment.CurrentDirectory = originalDirectory;
    try
    {
        Directory.Delete(temporaryDirectory, recursive: true);
    }
    catch
    {
        // Preserve the original test result if temporary cleanup is blocked.
    }
}
