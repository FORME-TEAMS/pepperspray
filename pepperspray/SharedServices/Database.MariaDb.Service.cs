using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using MySqlConnector;

namespace pepperspray.SharedServices
{
    /// <summary>
    /// Main-server database service for the .NET 8 MariaDB runtime.
    /// The legacy Read/Write callback boundary is preserved so feature services
    /// do not need to know about connection creation or disposal.
    /// </summary>
    internal sealed class Database : IDIService
    {
        internal sealed class NotFoundException : Exception
        {
        }

        internal sealed class ManagementCurrencyOutOfRangeException : Exception
        {
        }

        internal sealed class ManagementProtectedAccountException : Exception
        {
        }

        /// <summary>
        /// Signals that MariaDB did not confirm a transaction commit. The
        /// caller must not automatically replay the operation because the
        /// server may already have committed it.
        /// </summary>
        internal sealed class CommitOutcomeUnknownException : Exception
        {
            internal CommitOutcomeUnknownException(Exception innerException)
                : base("MariaDB did not confirm the transaction commit; the write outcome is unknown and must not be replayed automatically.", innerException)
            {
            }
        }

        internal sealed class ManagementIdempotencyConflictException : Exception
        {
            internal ManagementIdempotencyConflictException()
                : base("The idempotency key was already used with a different request payload.")
            {
            }
        }

        private string connectionString = string.Empty;
        private readonly ReaderWriterLockSlim operationLock = new ReaderWriterLockSlim(LockRecursionPolicy.NoRecursion);
        private bool stopping;

        public Database()
        {
        }

        public void Inject()
        {
            var host = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_HOST") ?? "127.0.0.1";
            var portText = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PORT") ?? "3306";
            var database = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_NAME");
            var user = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_USER");
            var password = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PASSWORD");

            if (!uint.TryParse(portText, out var port) || port == 0 || port > 65535)
            {
                throw new InvalidOperationException("PEPPERSPRAY_DB_PORT must be a valid TCP port.");
            }

            if (string.IsNullOrWhiteSpace(database))
            {
                throw new InvalidOperationException("Set PEPPERSPRAY_DB_NAME to the MariaDB schema name.");
            }

            if (string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password))
            {
                throw new InvalidOperationException("Set PEPPERSPRAY_DB_USER and PEPPERSPRAY_DB_PASSWORD before starting Pepperspray.");
            }

            var builder = new MySqlConnectionStringBuilder
            {
                Server = host,
                Port = port,
                Database = database,
                UserID = user,
                Password = password,
                Pooling = true,
                ConnectionTimeout = 5,
                DefaultCommandTimeout = 30
            };

            this.connectionString = builder.ConnectionString;
        }

        internal T Read<T>(Func<MariaDbDatabaseConnection, T> action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            this.operationLock.EnterReadLock();
            try
            {
                this.ThrowIfStopping();
                var connectionString = this.GetConnectionString();
                using (var connection = new MariaDbDatabaseConnection(connectionString))
                {
                    // Adapter query methods materialize their result sets before returning,
                    // so no reader or lazy enumerable outlives this connection scope.
                    return action(connection);
                }
            }
            finally
            {
                this.operationLock.ExitReadLock();
            }
        }

        internal void Write(Action<MariaDbDatabaseConnection> action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            this.operationLock.EnterWriteLock();
            try
            {
                this.ThrowIfStopping();
                var connectionString = this.GetConnectionString();
                using (var connection = new MariaDbDatabaseConnection(connectionString))
                {
                    connection.BeginTransaction();
                    try
                    {
                        action(connection);
                    }
                    catch
                    {
                        try
                        {
                            connection.RollbackTransaction();
                        }
                        catch (Exception rollbackException)
                        {
                            // Preserve the original write exception while still
                            // surfacing rollback failures to diagnostic listeners.
                            Trace.TraceError("MariaDB rollback failed: {0}", rollbackException);
                        }

                        throw;
                    }

                    try
                    {
                        connection.CommitTransaction();
                    }
                    catch (Exception commitException)
                    {
                        // A lost connection during COMMIT cannot tell this process
                        // whether MariaDB committed before the acknowledgement was
                        // lost. Never classify this as a safe-to-retry write.
                        Trace.TraceError(
                            "MariaDB transaction commit outcome is unknown; automatic replay is unsafe. Exception type: {0}",
                            commitException.GetType().Name);
                        throw new CommitOutcomeUnknownException(commitException);
                    }
                }
            }
            finally
            {
                this.operationLock.ExitWriteLock();
            }
        }


        /// <summary>
        /// Performs a bounded, read-only MariaDB connectivity probe for the
        /// loopback management API. Connection details and exception messages
        /// are deliberately never returned to the caller.
        /// </summary>
        internal object GetManagementHealthSnapshot()
        {
            var stopwatch = Stopwatch.StartNew();
            var checkedAtUtc = DateTimeOffset.UtcNow;
            var lockAcquired = false;

            try
            {
                // Management diagnostics must not queue indefinitely behind
                // application reads or a serialized write transaction.
                lockAcquired = this.operationLock.TryEnterReadLock(TimeSpan.FromSeconds(1));
                if (!lockAcquired)
                {
                    stopwatch.Stop();
                    return new
                    {
                        state = "busy",
                        elapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                        checkedAtUtc
                    };
                }

                this.ThrowIfStopping();
                using (var connection = new MySqlConnection(this.GetConnectionString()))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT 1;";
                        var result = Convert.ToInt32(command.ExecuteScalar());
                        if (result != 1)
                        {
                            throw new InvalidOperationException("MariaDB health probe returned an unexpected value.");
                        }
                    }
                }

                stopwatch.Stop();
                return new
                {
                    state = "connected",
                    elapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    checkedAtUtc
                };
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return new
                {
                    state = "unavailable",
                    elapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    errorType = exception.GetType().Name,
                    checkedAtUtc
                };
            }
            finally
            {
                if (lockAcquired)
                {
                    this.operationLock.ExitReadLock();
                }
            }
        }

        /// <summary>
        /// Returns bounded, non-secret account summaries for the local management UI.
        /// </summary>
        internal object GetManagementAccountsSnapshot(int limit)
        {
            var boundedLimit = Math.Max(1, Math.Min(limit, 100));
            return this.Read(connection => connection.UsersFindForManagement(boundedLimit)
                .Select(user => new
                {
                    id = user.Id,
                    username = user.Username,
                    status = user.Status,
                    adminFlags = user.AdminFlags,
                    currency = user.Currency,
                    createdAt = user.CreatedAt,
                    lastSeenAt = user.LastSeenAt,
                    totalSecondsOnline = user.TotalSecondsOnline
                })
                .ToArray());
        }

        /// <summary>
        /// Returns one account and its character summaries without loading
        /// password hashes, session tokens, appearance data or profile JSON.
        /// </summary>
        internal object GetManagementAccountSnapshot(uint accountId)
        {
            try
            {
                return this.Read(connection =>
                {
                    var user = connection.UserFindForManagement(accountId);
                    var characters = connection.CharactersFindByUserIdForManagement(accountId)
                        .Select(character => new
                        {
                            id = character.Id,
                            name = character.Name,
                            sex = character.Sex,
                            spouseId = character.SpouseId,
                            lastLogin = character.LastLogin,
                            avatarSlot = character.AvatarSlot,
                            photoSlots = character.NumberOfSlots
                        })
                        .ToArray();

                    return (object)new
                    {
                        account = new
                        {
                            id = user.Id,
                            username = user.Username,
                            status = user.Status,
                            adminFlags = user.AdminFlags,
                            currency = user.Currency,
                            createdAt = user.CreatedAt,
                            lastSeenAt = user.LastSeenAt,
                            totalSecondsOnline = user.TotalSecondsOnline
                        },
                        characters
                    };
                });
            }
            catch (NotFoundException)
            {
                return null;
            }
        }


        /// <summary>
        /// Applies a bounded currency delta inside the existing serialized MariaDB
        /// write transaction. The adapter locks and reads only the currency column.
        /// </summary>
        internal uint AdjustManagementCurrency(
            uint accountId,
            long delta,
            string idempotencyKey,
            string reason,
            out bool replayed)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length < 16 || idempotencyKey.Length > 128)
            {
                throw new ArgumentException("A valid management idempotency key is required.", nameof(idempotencyKey));
            }

            var requestPayload = System.Text.Json.JsonSerializer.Serialize(new
            {
                accountId,
                delta,
                reason = reason ?? string.Empty
            });
            var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey)));
            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(requestPayload)));
            uint updatedBalance = 0;
            var wasReplayed = false;

            this.Write(connection =>
            {
                updatedBalance = connection.UserAdjustCurrencyForManagementIdempotent(
                    keyHash, payloadHash, accountId, delta, out wasReplayed);
            });

            replayed = wasReplayed;
            return updatedBalance;
        }

        /// <summary>
        /// Clears a custom login response status so the legacy login response
        /// falls back to its normal "ok" value. Administrator accounts are protected.
        /// </summary>
        internal void ResetManagementLoginStatus(
            uint accountId,
            string idempotencyKey,
            string reason,
            out bool replayed)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length < 16 || idempotencyKey.Length > 128)
            {
                throw new ArgumentException("A valid management idempotency key is required.", nameof(idempotencyKey));
            }

            var requestPayload = System.Text.Json.JsonSerializer.Serialize(new
            {
                operation = "login_status_reset",
                accountId,
                reason = reason ?? string.Empty
            });
            var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey)));
            var payloadHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(requestPayload)));
            var wasReplayed = false;

            this.Write(connection =>
            {
                connection.UserResetLoginStatusForManagementIdempotent(
                    keyHash, payloadHash, accountId, out wasReplayed);
            });

            replayed = wasReplayed;
        }

        /// <summary>
        /// Looks up a previously submitted management operation by the digest
        /// of its idempotency key. The raw key is never persisted.
        /// </summary>
        /// <summary>
        /// Reports the selected schema and required runtime tables without
        /// applying DDL or changing database state.
        /// </summary>
        internal object GetManagementSchemaSnapshot()
        {
            return this.Read(connection => connection.GetManagementSchemaSnapshot());
        }

        internal object GetManagementIdempotencyStatus(string idempotencyKey)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey) ||
                idempotencyKey.Length < 16 || idempotencyKey.Length > 128 ||
                idempotencyKey.Any(character => character < 0x21 || character > 0x7e))
            {
                throw new ArgumentException("A valid management idempotency key is required.", nameof(idempotencyKey));
            }

            var keyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey)));
            return this.Read(connection => connection.ManagementIdempotencyFindForManagement(keyHash)
                ?? (object)new { state = "not_found" });
        }

        /// <summary>
        /// Stops admission of new database work and waits for operations that
        /// already hold the operation lock to leave their connection scopes.
        /// The lock is intentionally not disposed: late callers must be able
        /// to enter it and receive a deterministic shutdown rejection.
        /// </summary>
        internal void StopAcceptingOperations()
        {
            this.operationLock.EnterWriteLock();
            try
            {
                this.stopping = true;
            }
            finally
            {
                this.operationLock.ExitWriteLock();
            }
        }

        private void ThrowIfStopping()
        {
            if (this.stopping)
            {
                throw new InvalidOperationException("MariaDB operations are unavailable because server shutdown has started.");
            }
        }

        private string GetConnectionString()
        {
            if (string.IsNullOrEmpty(this.connectionString))
            {
                throw new InvalidOperationException("Database.Inject() must run before database operations.");
            }

            return this.connectionString;
        }
    }
}
