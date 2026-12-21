using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

using RSG;
using Serilog;
using Serilog.Events;
using pepperspray.CIO;
using pepperspray.Utils;
using pepperspray.ChatServer;
using pepperspray.RestAPIServer;
using pepperspray.LoginServer;
using pepperspray.Management;
using pepperspray.SharedServices;
using System.Globalization;

namespace pepperspray
{
  public class pepperspray
  {
    public pepperspray()
    {
    }

    public static int Main(String[] args)
    {
      try
      {
        return Run(args);
      }
      catch (Exception exception)
      {
        // Keep the process boundary predictable even when configuration or DI
        // initialization fails before listener shutdown coordination exists.
        try
        {
          Log.Fatal("Pepperspray terminated unexpectedly ({exceptionType}).",
            exception.GetType().Name);
        }
        catch
        {
          Console.Error.WriteLine("Pepperspray terminated unexpectedly (" +
            exception.GetType().Name + ").");
        }

        return 1;
      }
    }

    private static int Run(String[] args)
    {
      LegacyAssemblyResolver.Configure();
#if DEBUG
        Utils.Logging.ConfigureLogger(LogEventLevel.Verbose);
#else
        Utils.Logging.ConfigureLogger(LogEventLevel.Information);
        Utils.Logging.ConfigureExceptionHandler();
#endif

      var config = new Configuration(Path.Combine("peppersprayData", "configuration.xml"));
      DI.Register(config);

#if DEBUG
      var localhostAddress = IPAddress.Parse("127.0.0.1");
      config.ChatServerAddress = localhostAddress;
      config.RestAPIServerAddress = localhostAddress;
      config.LoginServerAddress = localhostAddress;
      config.CrossOriginAddress = localhostAddress;
      config.PlayerInactivityTimeout = 10 * 60;
#endif

      if (config.OverrideLocale != null)
      {
        Log.Information("Locale is overriden by the config and set to {local}", config.OverrideLocale);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CreateSpecificCulture(config.OverrideLocale);
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CreateSpecificCulture(config.OverrideLocale);
      }

      Log.Information("pepperspray v1.4_rc2");
      var coreServer = DI.Get<ChatServerListener>();
      var externalServer = DI.Get<RestAPIServerListener>();
      var loginServer = DI.Get<LoginServerListener>();
      var managementWebServer = DI.Get<ManagementWebServer>();
      var database = DI.Get<Database>();
      managementWebServer.RegisterShutdownHandlers();

      // One idempotent coordinator owns process shutdown. Stop the management
      // surface first so no new administrative work is admitted while game,
      // login, and REST services are draining.
      var shutdownStarted = 0;
      Action stopListeners = () =>
      {
        if (Interlocked.Exchange(ref shutdownStarted, 1) != 0)
        {
          return;
        }

        Log.Information("Pepperspray coordinated shutdown started.");

        // Stop every ingress before draining authenticated game sessions:
        // management and REST HTTP first, then LoginServer, and CoreServer last.
        // CoreServer remains available while existing players complete the
        // normal logout/persistence path, but no new login can be admitted.
        Action[] stopSteps =
        {
          managementWebServer.Stop,
          externalServer.Stop,
          loginServer.Stop,
          coreServer.Stop,
          database.StopAcceptingOperations
        };

        foreach (var stopStep in stopSteps)
        {
          try
          {
            stopStep();
          }
          catch (Exception exception)
          {
            // A failure in one listener must not prevent the remaining
            // services from receiving their shutdown request.
            Log.Error("A Pepperspray shutdown step failed ({exceptionType}).",
              exception.GetType().Name);
          }
        }

        Log.Information("Pepperspray coordinated shutdown sequence completed.");
      };

      Console.CancelKeyPress += (sender, eventArgs) => stopListeners();
      AppDomain.CurrentDomain.ProcessExit += (sender, eventArgs) => stopListeners();

      try
      {
        Promise<Nothing>.Race(
          coreServer.Listen(),
          externalServer.Listen(),
          loginServer.Listen(),
          managementWebServer.Listen()
        ).Join();
      }
      finally
      {
        // Also cover listener startup failures and an unexpected completion
        // of the main promise race, not only OS shutdown notifications.
        stopListeners();
      }

      return 0;
    }
  }
}
