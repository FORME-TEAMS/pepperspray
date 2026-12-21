using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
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

                RotateIfNeeded();
                File.AppendAllText(AuditPath, line);
            }
        }

        internal static object ReadRecent(int requestedLimit)
        {
            var limit = Math.Max(1, Math.Min(requestedLimit, 200));
            lock (Sync)
            {
                var recent = new Queue<JsonElement>();

                // Rotation stores the newest completed file as .1 and the oldest
                // retained file as .5. Read oldest-to-newest, then the active file,
                // so the bounded queue always returns the globally latest entries.
                for (var index = 5; index >= 1; index--)
                {
                    ReadFile(AuditPath + "." + index, recent, limit);
                }

                ReadFile(AuditPath, recent, limit);
                return recent.ToArray();
            }
        }

        private static void ReadFile(string path, Queue<JsonElement> recent, int limit)
        {
            if (!File.Exists(path))
            {
                return;
            }

            foreach (var line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                try
                {
                    using (var document = JsonDocument.Parse(line))
                    {
                        recent.Enqueue(document.RootElement.Clone());
                    }
                }
                catch (JsonException)
                {
                    // Ignore incomplete or malformed records without breaking
                    // the management audit viewer.
                }

                while (recent.Count > limit)
                {
                    recent.Dequeue();
                }
            }
        }

        private static void RotateIfNeeded()
        {
            const long maximumBytes = 10 * 1024 * 1024;
            const int retainedFiles = 5;

            var info = new FileInfo(AuditPath);
            if (!info.Exists || info.Length < maximumBytes)
            {
                return;
            }

            var oldest = AuditPath + "." + retainedFiles;
            if (File.Exists(oldest))
            {
                File.Delete(oldest);
            }

            for (var index = retainedFiles - 1; index >= 1; index--)
            {
                var source = AuditPath + "." + index;
                var destination = AuditPath + "." + (index + 1);
                if (File.Exists(source))
                {
                    if (File.Exists(destination))
                    {
                        File.Delete(destination);
                    }

                    File.Move(source, destination);
                }
            }

            var firstBackup = AuditPath + ".1";
            if (File.Exists(firstBackup))
            {
                File.Delete(firstBackup);
            }

            File.Move(AuditPath, firstBackup);
        }

    }

    internal sealed class ManagementDisconnectRequest
    {
        public string Reason { get; set; }
    }

    internal sealed class ManagementAccountStatusResetRequest
    {
        public string Reason { get; set; }
    }

    internal sealed class ManagementCurrencyAdjustmentRequest
    {
        public long Delta { get; set; }
        public string Reason { get; set; }
    }

    internal sealed class ManagementRoomSettingsRequest
    {
        public bool? IsMuted { get; set; }
        public bool? IsPrioritized { get; set; }
        public bool? SexAllowed { get; set; }
        public bool? VisibilityRestricted { get; set; }
        public double? SlowmodeSeconds { get; set; }
        public string Reason { get; set; }
    }

    internal sealed class ManagementRoomCloseRequest
    {
        public string Reason { get; set; }
    }

    internal sealed class ManagementGroupMemberRemovalRequest
    {
        public string Reason { get; set; }
    }
}
