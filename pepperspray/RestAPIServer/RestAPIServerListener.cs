using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net;

using Serilog;
using RSG;
using WatsonWebserver;
using HttpMultipartParser;
using pepperspray.CIO;
using pepperspray.RestAPIServer.Services;
using pepperspray.SharedServices;
using pepperspray.Utils;

namespace pepperspray.RestAPIServer
{
  internal class RestAPIServerListener: IDIService
  {
    internal static string worldDirectoryPath = Path.Combine("peppersprayData", "worlds");

    private LoginService loginService;
    private Configuration config;
    private Server server;
    private readonly object lifecycleLock = new object();
    private bool stopped;

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
      this.loginService = DI.Get<LoginService>();
    }

    internal void Stop()
    {
      Server current;
      lock (this.lifecycleLock)
      {
        if (this.stopped)
        {
          return;
        }

        this.stopped = true;
        current = this.server;
      }

      if (current == null)
      {
        return;
      }

      try
      {
        // Watson 2.1.7 exposes IDisposable; disposal stops its HttpListener.
        current.Dispose();
        Log.Information("REST API server stop requested.");
      }
      catch (Exception exception)
      {
        Log.Warning("REST API server shutdown failed ({exceptionType}).",
          exception.GetType().Name);
      }
    }

    internal IPromise<Nothing> Listen()
    {
      lock (this.lifecycleLock)
      {
        if (this.stopped)
        {
          throw new ObjectDisposedException("RestAPIServerListener");
        }
        if (this.server != null)
        {
          throw new InvalidOperationException("REST API server has already been started.");
        }
      }

      var ip = this.config.RestAPIServerAddress.ToString();
      var port = this.config.RestAPIServerPort;
      Log.Information("Binding {server} server to {ip}:{port}", "RestAPI", ip, port);

      var createdServer = new Server(ip, port, false, DefaultRoute);
      var startupRejected = false;
      lock (this.lifecycleLock)
      {
        if (this.stopped)
        {
          startupRejected = true;
        }
        else
        {
          this.server = createdServer;
        }
      }

      if (startupRejected)
      {
        try
        {
          createdServer.Dispose();
        }
        catch (Exception cleanupException)
        {
          Log.Warning("REST API rejected-start cleanup failed ({exceptionType}).",
            cleanupException.GetType().Name);
        }

        throw new ObjectDisposedException("RestAPIServerListener");
      }

      try
      {
        createdServer.StaticRoutes.Add(HttpMethod.GET, "/health", this.Health);
        createdServer.StaticRoutes.Add(HttpMethod.GET, "/getmoney", this.GetMoney);
        createdServer.StaticRoutes.Add(HttpMethod.POST, "/news.php", this.News);
        createdServer.StaticRoutes.Add(HttpMethod.POST, "/radio.php", this.Radio);

        new Controllers.WorldController(createdServer, new Storage.WorldStorage(this.config.Worlds.RamCacheCapacity));
        new Controllers.CharacterController(createdServer);
        new Controllers.FriendsController(createdServer);
        new Controllers.LoginController(createdServer);
        new Controllers.PhotoController(createdServer);
        new Controllers.GiftController(createdServer);
        new Controllers.OfflineMessageController(createdServer);
        new Controllers.BlacklistController(createdServer);

        // Watson 2.1.7 starts its HttpListener asynchronously from the
        // constructor. Wait for that background startup to finish before
        // reporting the REST API as ready.
        var startupDeadline = DateTime.UtcNow.AddSeconds(10);
        while (!createdServer.IsListening && DateTime.UtcNow < startupDeadline)
        {
          lock (this.lifecycleLock)
          {
            if (this.stopped)
            {
              throw new ObjectDisposedException("RestAPIServerListener");
            }
          }

          Thread.Sleep(10);
        }

        lock (this.lifecycleLock)
        {
          if (this.stopped)
          {
            throw new ObjectDisposedException("RestAPIServerListener");
          }
        }

        if (!createdServer.IsListening)
        {
          throw new InvalidOperationException("REST API listener did not start within 10 seconds.");
        }

        Log.Information("REST API server is listening on {ip}:{port}", ip, port);
        return new Promise<Nothing>();
      }
      catch
      {
        try
        {
          createdServer.Dispose();
        }
        catch (Exception cleanupException)
        {
          Log.Warning("REST API startup cleanup failed ({exceptionType}).",
            cleanupException.GetType().Name);
        }

        lock (this.lifecycleLock)
        {
          if (Object.ReferenceEquals(this.server, createdServer))
          {
            this.server = null;
          }
        }

        throw;
      }
    }

    internal HttpResponse Health(HttpRequest req)
    {
      return req.TextResponse("ok");
    }

    internal HttpResponse DefaultRoute(HttpRequest req)
    {
      Log.Debug("Unknown REST request on {url}", req.RawUrlWithQuery);
      return new HttpResponse(req, 404, null);
    }

    internal HttpResponse News(HttpRequest req)
    {
      var builder = new StringBuilder();
      foreach (var announcement in this.config.Announcements)
      {
        builder.AppendFormat(
          "{0}|{1}|{2}|{3}|{4}",
          announcement.Title,
          announcement.Text.Replace("\n", "").Replace("<br />", "<br>").Replace("<br/>", "<br>"),
          announcement.ImageURL ?? "",
          announcement.LinkURL ?? "",
          announcement == this.config.Announcements.Last() ? "" : "\n"
          );
      }

      return req.TextResponse(builder.ToString());
    }

    internal HttpResponse Radio(HttpRequest req)
    {
      try
      {
        string url = "no";
        var action = req.GetFormParameter("action");
        switch (action)
        {
          case "geturl":
            var id = req.GetFormParameter("level");
            this.config.Radiostations.TryGetValue(id, out url);

            return req.TextResponse(url);

          default:
            return req.FailureResponse();
        }
      }
      catch (ArgumentException)
      {
        return req.FailureResponse();
      }
    }

    internal HttpResponse GetMoney(HttpRequest req)
    {
      try
      {
        var user = this.loginService.AuthorizeUser(req.GetBearerToken());
        return req.TextResponse((user.Currency + this.config.Currency.Padding).ToString());
      }
      catch (Exception e)
      {
        Request.HandleException(req, e);
        if (e is LoginService.InvalidTokenException)
        {
          return req.FailureResponse();
        } 
        else
        {
          throw e;
        }
      }
    }

    internal HttpResponse OfflineMsgCheck(HttpRequest req)
    {
      return new HttpResponse(req, 200, null, "text/plain", "[]");
    }
  }
}
