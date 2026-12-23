using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using RSG;
using pepperspray.CIO;
using pepperspray.SharedServices;
using pepperspray.Utils;

namespace pepperspray.LoginServer
{
  internal class LoginServerListener: IDIService
  {
    internal class NotFoundException : Exception { }

    private Configuration config;
    private LoginService loginService;
    private CIO.CIOListener listener;

    private Dictionary<string, Client> loggedClients = new Dictionary<string, Client>();
    private HashSet<Client> activeClients = new HashSet<Client>();
    private bool stopping;

    public void Inject()
    {
      this.loginService = DI.Get<LoginService>();
      this.config = DI.Get<Configuration>();
    }

    internal void Stop()
    {
      Client[] clients;
      lock (this)
      {
        if (this.stopping)
        {
          return;
        }

        // Block registration before stopping accepts so an already accepted
        // socket cannot escape the shutdown snapshot.
        this.stopping = true;
      }

      this.listener?.Stop();

      lock (this)
      {
        clients = this.activeClients.ToArray();
        this.activeClients.Clear();
        this.loggedClients.Clear();
      }

      foreach (var client in clients)
      {
        try
        {
          client.Terminate();
        }
        catch (Exception exception)
        {
          Log.Warning("LoginServer client shutdown failed ({exceptionType}).",
            exception.GetType().Name);
        }
      }

      Log.Information("LoginServer shutdown requested for {clientCount} active client(s).",
        clients.Length);
    }

    private bool RegisterClient(Client client)
    {
      lock (this)
      {
        if (this.stopping)
        {
          return false;
        }

        this.activeClients.Add(client);
        return true;
      }
    }

    private void RemoveActiveClient(Client client)
    {
      lock (this)
      {
        this.activeClients.Remove(client);
      }
    }

    private bool TryRegisterToken(string token, Client client, bool inheritCharacter = false)
    {
      Client previousClient = null;
      lock (this)
      {
        if (this.stopping || !this.activeClients.Contains(client))
        {
          return false;
        }

        this.loggedClients.TryGetValue(token, out previousClient);
        if (inheritCharacter && previousClient != null)
        {
          client.LoggedCharacter = previousClient.LoggedCharacter;
        }

        this.loggedClients[token] = client;
      }

      // A token has exactly one active LoginServer socket. Terminate a
      // superseded connection outside the listener lock so its completion
      // callback can safely remove itself without blocking registration.
      if (previousClient != null && !Object.ReferenceEquals(previousClient, client))
      {
        try
        {
          previousClient.Terminate();
        }
        catch (Exception exception)
        {
          // Registration has already moved to the new client. A failure to
          // close the superseded socket must not make the new login appear
          // unsuccessful or roll back the token owner.
          Log.Warning("LoginServer could not immediately terminate a superseded client ({exceptionType}).",
            exception.GetType().Name);
        }
      }

      return true;
    }

    internal IPromise<Nothing> Listen()
    {
      var address = this.config.LoginServerAddress;
      var port = this.config.LoginServerPort;

      var newListener = new CIO.CIOListener("LoginServer");
      lock (this)
      {
        if (this.stopping)
        {
          return Nothing.Resolved();
        }

        this.listener = newListener;
      }

      var task = newListener
        .Bind(address, port)
        .Incoming()
        .Map(connection =>
        {
          Client client;
          try
          {
            client = new Client(connection);
          }
          catch (Exception exception)
          {
            // Accept has completed, but client initialization failed. Release
            // the socket immediately rather than leaking an untracked client.
            try
            {
              connection.Shutdown();
            }
            catch (Exception cleanupException)
            {
              Log.Warning("LoginServer failed-connection cleanup also failed ({exceptionType}).",
                cleanupException.GetType().Name);
            }

            Log.Warning("LoginServer could not initialize an accepted connection ({exceptionType}).",
              exception.GetType().Name);
            throw;
          }

          if (!this.RegisterClient(client))
          {
            client.Terminate();
            return (Client)null;
          }

          return client;
        })
        .Map<IPromise<Nothing>>(client =>
        {
          // A null client means shutdown rejected it after Accept. It must not
          // enter command processing or attempt token registration.
          if (client == null)
          {
            return Nothing.Resolved();
          }

          return client.EventStream().Map(ev =>
          {
            var commandName = ev.First().ToString();
            Log.Debug("LoginServer client {endpoint} processing command {cmd} with {argumentCount} arguments",
              client.ConnectionEndpoint, commandName, Math.Max(0, ev.Count() - 1));

            switch (ev.First().ToString())
            {
              case "addr":
                if (ev.Count() < 2)
                {
                  throw new Exception("invalid request");
                }

                var addr = ev.ElementAt(1).ToString() + ":0";
                client.ConnectionEndpoint = addr.Substring("::ffff:".Length);
                break;

              case "retokennect":
                if (ev.Count() < 2)
                {
                  throw new Exception("invalid request");
                }

                var token = ev.ElementAt(1).ToString();
                client.Token = token;
                if (!this.TryRegisterToken(token, client, true))
                {
                  client.Terminate();
                  break;
                }
                break;

              case "login request":
                if (ev.Count() < 4)
                {
                  throw new Exception("invalid request");
                }

                var username = ev.ElementAt(1).ToString();
                var passwordHash = ev.ElementAt(2).ToString();
                var protocolVersion = ev.ElementAt(3).ToString();

                try
                {
                  this.loginService.CheckProtocolVersion(protocolVersion);

                  var user = this.loginService.Login(client.ConnectionEndpoint, username, passwordHash);
                  client.Token = user.Token;
                  if (!this.TryRegisterToken(user.Token, client))
                  {
                    client.Terminate();
                    break;
                  }

                  client.Emit("login response", this.loginService.GetLoginResponseText(user));
                }
                catch (LoginService.InvalidPasswordException)
                {
                  client.Emit("login response", this.loginService.GetLoginFailedResponseText());
                }
                catch (LoginService.EndpointBannedException)
                {
                  client.Emit("login response", this.loginService.GetBannedResponseText());
                }
                catch (LoginService.NotFoundException)
                {
#if DEBUG
                    this.loginService.SignUp(client.ConnectionEndpoint, username, passwordHash);
#endif

                  client.Emit("login response", this.loginService.GetLoginFailedResponseText());
                }
                catch (LoginService.UnsupportedProtocolVersionException)
                {
                  client.Emit("login response", this.loginService.GetUnsupportedProtocolVersionResponseText());
                }
                break;
            }

            return Nothing.Resolved();
          })
          // EventStream.Map wraps the returned promise; flatten it so the
          // catch and cleanup handlers operate on IPromise<Nothing>.
          .Then(commandPromise => commandPromise)
          .Catch(e =>
          {
            Log.Warning("Caught exception during LoginServer ({exceptionType}), terminating connection of {endpoint}.",
              e.GetType().Name, client.ConnectionEndpoint);
            return new Nothing();
          })
          .Then(_ =>
          {
            this.RemoveClientIfCurrent(client);
            this.RemoveActiveClient(client);
            if (client.IsConnectionAlive)
            {
              client.Terminate();
            }
            return Nothing.Resolved();
          });
        });

      return task.Then(a => Nothing.Resolved());
    }

    private void RemoveClientIfCurrent(Client client)
    {
      if (client.Token == null)
      {
        return;
      }

      lock (this)
      {
        Client currentClient;
        if (this.loggedClients.TryGetValue(client.Token, out currentClient)
          && Object.ReferenceEquals(currentClient, client))
        {
          this.loggedClients.Remove(client.Token);
        }
      }
    }

    internal bool HasClient(string token)
    {
      lock (this)
      {
        return this.loggedClients.ContainsKey(token);
      }
    }

    internal Client FindClient(string token)
    {
      lock (this)
      {
        Client client = null;
        if (this.loggedClients.TryGetValue(token, out client))
        {
          return client;
        }
        else
        {
          throw new NotFoundException();
        }
      }
    }

    internal bool AssociateCharacter(string token, Character character)
    {
      lock (this)
      {
        Client client;
        if (!this.loggedClients.TryGetValue(token, out client))
        {
          return false;
        }

        client.LoggedCharacter = character;
        return true;
      }
    }

    internal IPromise<Nothing> Emit(uint characterId, params object[] data)
    {
      var promises = new List<IPromise<Nothing>>();
      lock(this)
      {
        foreach (var client in this.loggedClients.ToArray())
        {
          if (client.Value.LoggedCharacter != null && client.Value.LoggedCharacter.Id == characterId)
          {
            try
            {
              promises.Add(this.Emit(client.Key, data));
            }
            catch (NotFoundException)
            {

            }
          }
        }
      }

      if (promises.Count() == 0)
      {
        throw new NotFoundException();
      } else
      {
        return Combined.Promise(promises);
      }
    }

    internal IPromise<Nothing> Emit(string token, params object[] data)
    {
      lock (this)
      {
        if (this.stopping)
        {
          throw new NotFoundException();
        }

        Client client = null;
        if (this.loggedClients.TryGetValue(token, out client))
        {
          try
          {
            return client.Emit(data.ToArray());
          }
          catch (Exception)
          {
            this.loggedClients.Remove(token);

            throw new NotFoundException();
          }
        }
        else
        {
          throw new NotFoundException();
        }
      }
    }

    internal IPromise<Nothing> Broadcast(params object[] data)
    {
      var promises = new List<IPromise<Nothing>>();
      string[] tokens;

      lock (this)
      {
        // Snapshot the keys so a failed client can be removed while the
        // broadcast is being dispatched without invalidating enumeration.
        tokens = this.loggedClients.Keys.ToArray();
      }

      foreach (var token in tokens)
      {
        try
        {
          promises.Add(this.Emit(token, data));
        }
        catch (NotFoundException) { }
      }

      return Combined.Promise(promises);
    }
  }
}
