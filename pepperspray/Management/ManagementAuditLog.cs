using System;
using System.IO;
using System.Text.Json;

namespace pepperspray.Management
{
    /// <summary>
    /// Append-only JSONL audit trail for management mutations.
    /// Secrets and network tokens must never be written here.
    /// </summary>
    internal static class ManagementAuditLog
    {
        private static readonly object Sync = new object();
        private static readonly string AuditPath = Path.Combine(
            "peppersprayData", "management", "audit.jsonl");

        internal static void Record(string action, uint targetId, string reason, string outcome)
        {
            var entry = new
            {
                timestampUtc = DateTimeOffset.UtcNow,
                action,
                targetId,
                reason,
                outcome,
                actor = "local-management-token"
            };

            var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
            lock (Sync)
            {
                var directory = Path.GetDirectoryName(AuditPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.AppendAllText(AuditPath, line);
            }
        }
    }

    internal sealed class ManagementDisconnectRequest
    {
        public string Reason { get; set; }
    }
}
