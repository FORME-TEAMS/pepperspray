using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

using RSG;
using Serilog;
using pepperspray.SharedServices;
using pepperspray.CIO;
using pepperspray.ChatServer;

namespace pepperspray.Management
{
    /// <summary>
    /// Local-only management HTTP host for operational inspection and audited
    /// administrative actions. Private APIs require the management token.
    /// </summary>
    internal sealed class ManagementWebServer : IDIService
    {
        internal const int Port = 8050;

        private WebApplication application;
        private ChatManager chatManager;
        private Database database;
        private Configuration config;
        private string managementToken;
        private readonly object lifecycleLock = new object();
        private bool stopped;

        public void Inject()
        {
            this.chatManager = DI.Get<ChatManager>();
            this.database = DI.Get<Database>();
            this.config = DI.Get<Configuration>();
            this.managementToken = Environment.GetEnvironmentVariable("PEPPERSPRAY_MANAGEMENT_TOKEN");
        }

        internal void Stop()
        {
            WebApplication host;
            lock (this.lifecycleLock)
            {
                if (this.stopped)
                {
                    return;
                }

                this.stopped = true;
                host = this.application;
            }

            if (host == null)
            {
                return;
            }

            try
            {
                host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Log.Information("Management web backend stopped.");
            }
            catch (Exception exception)
            {
                Log.Warning("Management web backend shutdown failed ({exceptionType}).",
                    exception.GetType().Name);
            }
            finally
            {
                try
                {
                    host.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    Log.Warning("Management web backend disposal failed ({exceptionType}).",
                        exception.GetType().Name);
                }
                finally
                {
                    lock (this.lifecycleLock)
                    {
                        if (Object.ReferenceEquals(this.application, host))
                        {
                            this.application = null;
                        }
                    }
                }
            }
        }

        internal IPromise<Nothing> Listen()
        {
            // Serialize startup with Stop(). A shutdown request must never be
            // lost between the initial state check and host publication/start.
            lock (this.lifecycleLock)
            {
                if (this.stopped)
                {
                    throw new ObjectDisposedException("ManagementWebServer");
                }
                if (this.application != null)
                {
                    throw new InvalidOperationException("Management web server has already been started.");
                }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                Args = Array.Empty<string>(),
                ApplicationName = typeof(ManagementWebServer).Assembly.FullName
            });

            // Bind explicitly to IPv4 loopback. The management surface must not
            // become reachable from a LAN or the public Internet by configuration.
            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Listen(IPAddress.Loopback, Port);

                // Management endpoints accept only small JSON commands. Bound
                // request bodies and connection waits to limit resource retention
                // by oversized or deliberately slow local requests.
                options.Limits.MaxRequestBodySize = 64 * 1024;
                options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
                options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(30);
            });

            this.application = builder.Build();

            this.application.Use(async (context, next) =>
            {
                var remoteAddress = context.Connection.RemoteIpAddress;
                if (remoteAddress == null || !IPAddress.IsLoopback(remoteAddress))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                // Keep liveness and basic process status available to local probes.
                // All account/session/world/configuration data requires an explicit
                // high-entropy management token supplied in a request header.
                var requestPath = context.Request.Path;
                var requiresManagementToken =
                    requestPath.StartsWithSegments("/api") &&
                    !requestPath.Equals(new PathString("/api/status"));

                if (requiresManagementToken)
                {
                    if (string.IsNullOrEmpty(this.managementToken) || this.managementToken.Length < 32)
                    {
                        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                        await context.Response.WriteAsJsonAsync(new
                        {
                            error = "management_auth_not_configured",
                            message = "Set PEPPERSPRAY_MANAGEMENT_TOKEN to a random value of at least 32 characters."
                        });
                        return;
                    }

                    var suppliedToken = context.Request.Headers["X-Management-Token"].ToString();
                    var expectedBytes = Encoding.UTF8.GetBytes(this.managementToken);
                    var suppliedBytes = Encoding.UTF8.GetBytes(suppliedToken);
                    if (suppliedBytes.Length != expectedBytes.Length ||
                        !CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        await context.Response.WriteAsJsonAsync(new
                        {
                            error = "management_auth_required"
                        });
                        return;
                    }
                }

                context.Response.Headers["Cache-Control"] = "no-store";
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["X-Frame-Options"] = "DENY";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                context.Response.Headers["Content-Security-Policy"] =
                    "default-src 'none'; base-uri 'none'; frame-ancestors 'none'";

                await next();
            });

            this.application.MapGet("/", () =>
                Results.Content(
                    "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
                    "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
                    "<title>Pepperspray Management</title></head><body>" +
                    "<main><h1>Pepperspray Management</h1>" +
                    "<p>Management backend is running on the local machine.</p>" +
                    "<p>The final interface layout will be added after the owner supplies the design.</p>" +
                    "<p><a href=\"/api/status\">Read server process status</a></p></main>" +
                    "</body></html>",
                    "text/html; charset=utf-8"));

            this.application.MapGet("/health", () => Results.Json(new
            {
                status = "ok",
                service = "management-web",
                timestampUtc = DateTimeOffset.UtcNow
            }));

            this.application.MapGet("/api/status", () =>
                Results.Json(ManagementRuntimeStatus.Capture()));

            this.application.MapGet("/api/world", () =>
                Results.Json(this.chatManager.GetManagementWorldSnapshot()));

            this.application.MapGet("/api/players", () =>
                Results.Json(this.chatManager.GetManagementPlayersSnapshot()));

            this.application.MapGet("/api/players/{characterId}", (uint characterId) =>
            {
                var player = this.chatManager.GetManagementPlayerSnapshot(characterId);
                return player == null ? Results.NotFound() : Results.Json(player);
            });

            this.application.MapGet("/api/sessions", () =>
                Results.Json(this.chatManager.GetManagementSessionsSnapshot()));

            this.application.MapGet("/api/accounts", (int? limit) =>
                Results.Json(this.database.GetManagementAccountsSnapshot(limit ?? 50)));

            this.application.MapGet("/api/accounts/{accountId}", (uint accountId) =>
            {
                var account = this.database.GetManagementAccountSnapshot(accountId);
                return account == null ? Results.NotFound() : Results.Json(account);
            });

            this.application.MapPost("/api/accounts/{accountId}/status/reset",
                (uint accountId, ManagementAccountStatusResetRequest request, HttpRequest httpRequest) =>
                {
                    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].ToString();
                    if (idempotencyKey.Length < 16 || idempotencyKey.Length > 128 ||
                        idempotencyKey.Any(character => character < 0x21 || character > 0x7e))
                    {
                        return Results.BadRequest(new
                        {
                            error = "idempotency_key_required",
                            header = "Idempotency-Key",
                            minimumLength = 16,
                            maximumLength = 128,
                            allowedCharacters = "printable ASCII without spaces"
                        });
                    }
                    var reason = (request?.Reason ?? string.Empty).Trim();
                    if (reason.Length < 3 || reason.Length > 200)
                    {
                        return Results.BadRequest(new
                        {
                            error = "invalid_reason",
                            minimumLength = 3,
                            maximumLength = 200
                        });
                    }

                    ManagementAuditLog.Record(
                        "account.login_status_reset.requested", accountId, reason, "pending");

                    try
                    {
                        this.database.ResetManagementLoginStatus(
                            accountId, idempotencyKey, reason, out var replayed);
                        var outcome = replayed ? "replayed" : "applied";
                        if (!TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, outcome))
                        {
                            return Results.Json(new
                            {
                                error = "operation_completed_audit_write_failed",
                                accountId,
                                state = replayed ? "replayed" : "completed",
                                reconciliationRequired = true,
                                automaticRetry = false
                            }, statusCode: StatusCodes.Status503ServiceUnavailable);
                        }

                        return Results.Json(new
                        {
                            accountId,
                            loginResponse = "ok",
                            state = replayed ? "replayed" : "reset",
                            idempotentReplay = replayed
                        });
                    }
                    catch (Database.NotFoundException)
                    {
                        TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, "account_not_found");
                        return Results.NotFound(new { error = "account_not_found", accountId });
                    }
                    catch (Database.ManagementProtectedAccountException)
                    {
                        TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, "protected_admin_account");
                        return Results.Conflict(new { error = "protected_admin_account", accountId });
                    }
                    catch (Database.ManagementIdempotencyConflictException)
                    {
                        TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, "idempotency_key_payload_conflict");
                        return Results.Conflict(new
                        {
                            error = "idempotency_key_reused_with_different_request",
                            accountId
                        });
                    }
                    catch (Database.CommitOutcomeUnknownException)
                    {
                        TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, "outcome_unknown");
                        return Results.Json(new
                        {
                            error = "database_commit_outcome_unknown",
                            accountId,
                            state = "reconciliation_required",
                            automaticRetry = false
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }
                    catch
                    {
                        TryRecordCompletion(
                            "account.login_status_reset.completed", accountId, reason, "failed");
                        throw;
                    }
                });

            this.application.MapPost("/api/accounts/{accountId}/currency",
                (uint accountId, ManagementCurrencyAdjustmentRequest request, HttpRequest httpRequest) =>
                {
                    var idempotencyKey = httpRequest.Headers["Idempotency-Key"].ToString();
                    if (idempotencyKey.Length < 16 || idempotencyKey.Length > 128 ||
                        idempotencyKey.Any(character => character < 0x21 || character > 0x7e))
                    {
                        return Results.BadRequest(new
                        {
                            error = "idempotency_key_required",
                            header = "Idempotency-Key",
                            minimumLength = 16,
                            maximumLength = 128,
                            allowedCharacters = "printable ASCII without spaces"
                        });
                    }
                    if (request == null || request.Delta == 0 ||
                        request.Delta < -1000000000L || request.Delta > 1000000000L)
                    {
                        return Results.BadRequest(new
                        {
                            error = "invalid_currency_delta",
                            minimum = -1000000000L,
                            maximum = 1000000000L,
                            zeroAllowed = false
                        });
                    }

                    var reason = (request.Reason ?? string.Empty).Trim();
                    if (reason.Length < 3 || reason.Length > 200)
                    {
                        return Results.BadRequest(new
                        {
                            error = "invalid_reason",
                            minimumLength = 3,
                            maximumLength = 200
                        });
                    }

                    var auditReason = "delta=" + request.Delta + "; " + reason;
                    ManagementAuditLog.Record(
                        "account.currency.requested", accountId, auditReason, "pending");

                    try
                    {
                        var balance = this.database.AdjustManagementCurrency(
                            accountId, request.Delta, idempotencyKey, reason, out var replayed);
                        var outcome = replayed ? "replayed" : "applied";
                        if (!TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, outcome))
                        {
                            return Results.Json(new
                            {
                                error = "operation_completed_audit_write_failed",
                                accountId,
                                currency = balance,
                                delta = request.Delta,
                                state = replayed ? "replayed" : "completed",
                                reconciliationRequired = true,
                                automaticRetry = false
                            }, statusCode: StatusCodes.Status503ServiceUnavailable);
                        }

                        return Results.Json(new
                        {
                            accountId,
                            currency = balance,
                            delta = request.Delta,
                            state = outcome,
                            idempotentReplay = replayed
                        });
                    }
                    catch (Database.NotFoundException)
                    {
                        TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, "account_not_found");
                        return Results.NotFound(new { error = "account_not_found", accountId });
                    }
                    catch (Database.ManagementCurrencyOutOfRangeException)
                    {
                        TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, "balance_out_of_range");
                        return Results.Conflict(new { error = "currency_balance_out_of_range", accountId });
                    }
                    catch (Database.ManagementIdempotencyConflictException)
                    {
                        TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, "idempotency_key_payload_conflict");
                        return Results.Conflict(new
                        {
                            error = "idempotency_key_reused_with_different_request",
                            accountId
                        });
                    }
                    catch (Database.CommitOutcomeUnknownException)
                    {
                        TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, "outcome_unknown");
                        return Results.Json(new
                        {
                            error = "database_commit_outcome_unknown",
                            accountId,
                            state = "reconciliation_required",
                            automaticRetry = false
                        }, statusCode: StatusCodes.Status503ServiceUnavailable);
                    }
                    catch
                    {
                        TryRecordCompletion(
                            "account.currency.completed", accountId, auditReason, "failed");
                        throw;
                    }
                });

            this.application.MapPost("/api/players/{characterId}/disconnect",
                (uint characterId, ManagementDisconnectRequest request) =>
                {
                    var reason = (request?.Reason ?? string.Empty).Trim();
                    if (reason.Length > 200)
                    {
                        return Results.BadRequest(new { error = "reason_too_long", maximumLength = 200 });
                    }

                    if (string.IsNullOrWhiteSpace(reason))
                    {
                        reason = "Disconnected by local administrator";
                    }

                    ManagementAuditLog.Record("player.disconnect.requested", characterId, reason, "pending");
                    var disconnected = this.chatManager.DisconnectPlayerForManagement(characterId, reason);
                    ManagementAuditLog.Record(
                        "player.disconnect.completed", characterId, reason,
                        disconnected ? "accepted" : "player_not_online");

                    return disconnected
                        ? Results.Accepted($"/api/players/{characterId}", new { characterId, state = "disconnecting" })
                        : Results.NotFound(new { error = "player_not_online", characterId });
                });

            this.application.MapGet("/api/rooms", () =>
                Results.Json(this.chatManager.GetManagementRoomsSnapshot()));

            this.application.MapGet("/api/rooms/{identifier}", (string identifier) =>
            {
                var room = this.chatManager.GetManagementRoomSnapshot(identifier);
                return room == null ? Results.NotFound() : Results.Json(room);
            });


            this.application.MapPut("/api/rooms/{identifier}/settings",
                (string identifier, ManagementRoomSettingsRequest request) =>
                {
                    if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 128 || request == null)
                    {
                        return Results.BadRequest(new { error = "invalid_room_settings_request" });
                    }

                    var hasSetting = request.IsMuted.HasValue || request.IsPrioritized.HasValue ||
                        request.SexAllowed.HasValue || request.VisibilityRestricted.HasValue ||
                        request.SlowmodeSeconds.HasValue;
                    if (!hasSetting)
                    {
                        return Results.BadRequest(new { error = "no_settings_supplied" });
                    }

                    if (request.SlowmodeSeconds.HasValue &&
                        (double.IsNaN(request.SlowmodeSeconds.Value) || double.IsInfinity(request.SlowmodeSeconds.Value) ||
                         request.SlowmodeSeconds.Value < 0 || request.SlowmodeSeconds.Value > 3600))
                    {
                        return Results.BadRequest(new { error = "invalid_slowmode_seconds", minimum = 0, maximum = 3600 });
                    }

                    var reason = (request.Reason ?? string.Empty).Trim();
                    if (reason.Length < 3 || reason.Length > 200)
                    {
                        return Results.BadRequest(new { error = "invalid_reason", minimumLength = 3, maximumLength = 200 });
                    }

                    var requested = "muted=" + (request.IsMuted?.ToString() ?? "unchanged") +
                        "; prioritized=" + (request.IsPrioritized?.ToString() ?? "unchanged") +
                        "; sexAllowed=" + (request.SexAllowed?.ToString() ?? "unchanged") +
                        "; visibilityRestricted=" + (request.VisibilityRestricted?.ToString() ?? "unchanged") +
                        "; slowmodeSeconds=" + (request.SlowmodeSeconds?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unchanged") +
                        "; " + reason;
                    ManagementAuditLog.Record("room.settings.requested", 0, "room=" + identifier + "; " + requested, "pending");
                    var updated = this.chatManager.UpdateManagementRoomSettings(identifier, request, out var error);
                    ManagementAuditLog.Record("room.settings.completed", 0, "room=" + identifier + "; " + requested, updated == null ? error : "applied");

                    if (updated == null && error == "room_not_found")
                    {
                        return Results.NotFound(new { error, identifier });
                    }

                    if (updated == null && error == "permanent_room_protected")
                    {
                        return Results.Conflict(new { error, identifier });
                    }

                    return updated == null
                        ? Results.BadRequest(new { error })
                        : Results.Json(updated);
                });

            this.application.MapPost("/api/rooms/{identifier}/close",
                (string identifier, ManagementRoomCloseRequest request) =>
                {
                    if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 128)
                    {
                        return Results.BadRequest(new { error = "invalid_room_identifier" });
                    }

                    var reason = (request?.Reason ?? string.Empty).Trim();
                    if (reason.Length < 3 || reason.Length > 200)
                    {
                        return Results.BadRequest(new
                        {
                            error = "invalid_reason",
                            minimumLength = 3,
                            maximumLength = 200
                        });
                    }

                    var auditReason = "room=" + identifier + "; " + reason;
                    ManagementAuditLog.Record("room.close.requested", 0, auditReason, "pending");

                    var result = this.chatManager.CloseManagementRoom(identifier, out var error);
                    ManagementAuditLog.Record(
                        "room.close.completed", 0, auditReason,
                        result ? "accepted" : error);

                    if (!result && error == "room_not_found")
                    {
                        return Results.NotFound(new { error, identifier });
                    }

                    if (!result && error == "permanent_room_protected")
                    {
                        return Results.Conflict(new { error, identifier });
                    }

                    return result
                        ? Results.Accepted($"/api/rooms/{Uri.EscapeDataString(identifier)}",
                            new { identifier, state = "closing" })
                        : Results.Conflict(new { error, identifier });
                });

            this.application.MapGet("/api/groups", () =>
                Results.Json(this.chatManager.GetManagementGroupsSnapshot()));

            this.application.MapGet("/api/groups/{groupId:int}", (int groupId) =>
            {
                var group = this.chatManager.GetManagementGroupSnapshot(groupId);
                return group == null ? Results.NotFound() : Results.Json(group);
            });

            this.application.MapPost("/api/groups/{groupId:int}/members/{characterId}/remove",
                (int groupId, uint characterId, ManagementGroupMemberRemovalRequest request) =>
                {
                    if (groupId < 0 || characterId == 0)
                    {
                        return Results.BadRequest(new { error = "invalid_group_or_character_id" });
                    }

                    var reason = (request?.Reason ?? string.Empty).Trim();
                    if (reason.Length < 3 || reason.Length > 200)
                    {
                        return Results.BadRequest(new { error = "invalid_reason", minimumLength = 3, maximumLength = 200 });
                    }

                    var auditReason = "group=" + groupId + "; character=" + characterId + "; " + reason;
                    ManagementAuditLog.Record("group.member.remove.requested", characterId, auditReason, "pending");
                    var result = this.chatManager.RemoveManagementPlayerFromGroup(groupId, characterId, out var error);
                    ManagementAuditLog.Record("group.member.remove.completed", characterId, auditReason, result ? "applied" : error);

                    if (!result && error == "group_not_found")
                    {
                        return Results.NotFound(new { error, groupId });
                    }

                    if (!result && error == "player_not_online")
                    {
                        return Results.NotFound(new { error, characterId });
                    }

                    if (!result)
                    {
                        return Results.Conflict(new { error, groupId, characterId });
                    }

                    return Results.Accepted($"/api/groups/{groupId}", new
                    {
                        groupId,
                        characterId,
                        state = "removed_from_group",
                        replacement = "private_group"
                    });
                });

            this.application.MapGet("/api/database", () =>
                Results.Json(this.database.GetManagementHealthSnapshot()));

            this.application.MapGet("/api/database/schema", () =>
                Results.Json(this.database.GetManagementSchemaSnapshot()));

            this.application.MapGet("/api/services", async () =>
            {
                var probes = await Task.WhenAll(
                    ProbeTcpAsync("chat", this.config.ChatServerAddress, this.config.ChatServerPort),
                    ProbeTcpAsync("login", this.config.LoginServerAddress, this.config.LoginServerPort),
                    ProbeTcpAsync("rest", this.config.RestAPIServerAddress, this.config.RestAPIServerPort));

                return Results.Json(new
                {
                    capturedAtUtc = DateTimeOffset.UtcNow,
                    services = probes
                });
            });

            this.application.MapGet("/api/config", () =>
                Results.Json(this.config.GetManagementSnapshot()));

            this.application.MapGet("/api/operations/status", (HttpRequest request) =>
            {
                var idempotencyKey = request.Headers["Idempotency-Key"].ToString();
                try
                {
                    var status = this.database.GetManagementIdempotencyStatus(idempotencyKey);
                    return Results.Json(status);
                }
                catch (ArgumentException)
                {
                    return Results.BadRequest(new
                    {
                        error = "idempotency_key_required",
                        header = "Idempotency-Key",
                        minimumLength = 16,
                        maximumLength = 128,
                        allowedCharacters = "printable ASCII without spaces"
                    });
                }
            });

            this.application.MapGet("/api/audit", (int? limit) =>
                Results.Json(ManagementAuditLog.ReadRecent(limit ?? 100)));

            try
            {
                this.application.StartAsync().GetAwaiter().GetResult();
            }
            catch
            {
                var failedHost = this.application;
                this.application = null;
                try
                {
                    if (failedHost != null)
                    {
                        failedHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
                    }
                }
                catch (Exception disposalException)
                {
                    Log.Warning("Management web startup cleanup failed ({exceptionType}).",
                        disposalException.GetType().Name);
                }

                throw;
            }

            Log.Information(
                "Management web backend is listening on http://127.0.0.1:{port}",
                Port);

            // Match the existing long-lived listener contract. Console and
            // process-exit handlers stop and dispose this host before process exit.
            return new Promise<Nothing>();
            }
        }

        private static bool TryRecordCompletion(string action, uint targetId, string reason, string outcome)
        {
            try
            {
                ManagementAuditLog.Record(action, targetId, reason, outcome);
                return true;
            }
            catch (Exception exception)
            {
                // A failed completion-audit append must not turn a committed
                // database mutation into an ordinary, misleading HTTP 500.
                Log.Error(
                    exception,
                    "Management completion audit append failed for {Action} target {TargetId}",
                    action,
                    targetId);
                return false;
            }
        }

        private static async Task<object> ProbeTcpAsync(string name, IPAddress address, int port)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                using (var client = new TcpClient(address.AddressFamily))
                {
                    var connectTask = client.ConnectAsync(address, port);
                    var completed = await Task.WhenAny(connectTask, Task.Delay(TimeSpan.FromSeconds(1)));
                    if (!Object.ReferenceEquals(completed, connectTask))
                    {
                        stopwatch.Stop();
                        return new
                        {
                            name,
                            state = "timeout",
                            address = address.ToString(),
                            port,
                            elapsedMilliseconds = stopwatch.ElapsedMilliseconds
                        };
                    }

                    await connectTask;
                    stopwatch.Stop();
                    return new
                    {
                        name,
                        state = "listening",
                        address = address.ToString(),
                        port,
                        elapsedMilliseconds = stopwatch.ElapsedMilliseconds
                    };
                }
            }
            catch (SocketException exception)
            {
                stopwatch.Stop();
                return new
                {
                    name,
                    state = "unavailable",
                    address = address.ToString(),
                    port,
                    elapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    errorCode = exception.SocketErrorCode.ToString()
                };
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return new
                {
                    name,
                    state = "error",
                    address = address.ToString(),
                    port,
                    elapsedMilliseconds = stopwatch.ElapsedMilliseconds,
                    errorType = exception.GetType().Name
                };
            }
        }

    }

    internal sealed class ManagementRuntimeStatus
    {
        public string Service { get; private set; }
        public string State { get; private set; }
        public int ProcessId { get; private set; }
        public string RuntimeVersion { get; private set; }
        public DateTimeOffset StartedAtUtc { get; private set; }
        public DateTimeOffset CapturedAtUtc { get; private set; }
        public double UptimeSeconds { get; private set; }
        public long WorkingSetBytes { get; private set; }
        public long ManagedMemoryBytes { get; private set; }
        public double ProcessCpuSeconds { get; private set; }

        private ManagementRuntimeStatus()
        {
        }

        internal static ManagementRuntimeStatus Capture()
        {
            using (var process = Process.GetCurrentProcess())
            {
                var startedAt = new DateTimeOffset(process.StartTime.ToUniversalTime());
                var capturedAt = DateTimeOffset.UtcNow;

                return new ManagementRuntimeStatus
                {
                    Service = "pepperspray",
                    State = "running",
                    ProcessId = Environment.ProcessId,
                    RuntimeVersion = Environment.Version.ToString(),
                    StartedAtUtc = startedAt,
                    CapturedAtUtc = capturedAt,
                    UptimeSeconds = Math.Max(0, (capturedAt - startedAt).TotalSeconds),
                    WorkingSetBytes = process.WorkingSet64,
                    ManagedMemoryBytes = GC.GetTotalMemory(false),
                    ProcessCpuSeconds = process.TotalProcessorTime.TotalSeconds
                };
            }
        }
    }
}
