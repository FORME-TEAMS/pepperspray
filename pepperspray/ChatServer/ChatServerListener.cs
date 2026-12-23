using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.Threading.Tasks;
using System.Threading;

using RSG;
using Serilog;
using Serilog.Events;
using pepperspray.CIO;
using pepperspray.Utils;
using pepperspray.ChatServer;
using pepperspray.RestAPIServer;
using pepperspray.SharedServices;
using pepperspray.ChatServer.Game;

namespace pepperspray.ChatServer
{
  internal class ChatServerListener: IDIService
  {
    private Configuration config;
    private ChatManager coreServer;
    private CIO.CIOListener listener;
    private readonly HashSet<CIOSocket> activeConnections = new HashSet<CIOSocket>();
    private bool stopped;

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
      this.coreServer = DI.Get<ChatManager>();
    }

    internal void Stop()
    {
      lock (this)
      {
        if (this.stopped)
        {
          return;
        }

        // Close the registration gate before stopping the accept loop.
        this.stopped = true;
      }

      this.listener?.Stop();
      this.coreServer.StopBackgroundWorkers();

      // Preserve the existing logout/persistence path for authenticated players.
      this.coreServer.DrainOnlinePlayers(TimeSpan.FromSeconds(12));

      CIOSocket[] remaining;
      lock (this)
      {
        remaining = this.activeConnections.ToArray();
        this.activeConnections.Clear();
      }

      // Includes unauthenticated and partially initialized connections.
      // Close outside the listener lock so socket callbacks cannot block it.
      foreach (var connection in remaining)
      {
        try
        {
          connection.Shutdown();
        }
        catch (Exception exception)
        {
          Log.Warning("CoreServer connection shutdown failed ({exceptionType}).",
            exception.GetType().Name);
        }
      }

      Log.Information("CoreServer shutdown closed {connectionCount} remaining connection(s).",
        remaining.Length);
    }

    private bool RegisterConnection(CIOSocket connection)
    {
      lock (this)
      {
        if (this.stopped)
        {
          return false;
        }

        this.activeConnections.Add(connection);
        return true;
      }
    }

    private void RemoveConnection(CIOSocket connection)
    {
      lock (this)
      {
        this.activeConnections.Remove(connection);
      }
    }

    internal IPromise<Nothing> Listen()
    {
      var newListener = new CIO.CIOListener("CoreServer");
      lock (this)
      {
        if (this.stopped)
        {
          return Nothing.Resolved();
        }

        this.listener = newListener;
      }

      return newListener
        .Bind(this.config.ChatServerAddress, this.config.ChatServerPort)
        .Incoming()
        .Map(connection =>
        {
          if (!this.RegisterConnection(connection))
          {
            // The shutdown gate won the race after Accept completed. Do not
            // create a PlayerHandle for a socket that is already being closed.
            try
            {
              connection.Shutdown();
            }
            catch (Exception exception)
            {
              Log.Warning("Rejected CoreServer connection cleanup failed ({exceptionType}).",
                exception.GetType().Name);
            }

            return new { Connection = connection, Player = (PlayerHandle)null };
          }

          try
          {
            return new { Connection = connection, Player = this.coreServer.ConnectPlayer(connection) };
          }
          catch (Exception exception)
          {
            // The connection is already tracked. If PlayerHandle/EventStream
            // construction fails, release both the tracking entry and socket
            // instead of retaining an orphan until process shutdown.
            this.RemoveConnection(connection);
            try
            {
              connection.Shutdown();
            }
            catch (Exception cleanupException)
            {
              Log.Warning("CoreServer failed-connection cleanup also failed ({exceptionType}).",
                cleanupException.GetType().Name);
            }

            Log.Warning("CoreServer could not initialize an accepted connection ({exceptionType}).",
              exception.GetType().Name);
            throw;
          }
        })
         .Map<IPromise<Nothing>>(session =>
         {
           // A null player represents a connection rejected by the shutdown
           // gate; it must not enter the player stream or logout lifecycle.
           if (session.Player == null)
           {
             return Nothing.Resolved();
           }

           return session.Player.Stream.Stream()
          // Stream.Map produces a promise whose value is the message-processing
          // promise; flatten it before attaching completion and error handlers.
          .Map(ev => this.coreServer.ProcessMessage(session.Player, ev))
          .Then(messagePromise => messagePromise)
          .Then(_ =>
          {
            Log.Information("Input stream of {player} finished", session.Player.Digest);
            return Nothing.Resolved();
          })
          .Catch(ex =>
          {
            if (session.Player.Stream.IsConnectionAlive)
            {
              Log.Warning("Input stream of {player} rejected and is being terminated due to unhandled exception ({exceptionType}).", session.Player.Digest, ex.GetType().Name);
            }
            else
            {
              Log.Debug("Input stream of {player} ended on rejected state ({exceptionType}); already terminated.", session.Player.Digest, ex.GetType().Name);
            }

            return new Nothing();
          })
          .Then(_ =>
          {
            // Always run the idempotent logout transition, including when the
            // peer has already closed the socket. Remote EOF must not leave a
            // stale player in World or skip offline persistence.
            this.coreServer.PlayerLoggedOff(session.Player);

            if (session.Player.Stream.IsConnectionAlive)
            {
              Log.Debug("Terminating connection of {player}", session.Player.Digest);
              session.Player.Stream.Terminate();
            }

            this.RemoveConnection(session.Connection);
            return Nothing.Resolved();
          });
         }).Then(a => Nothing.Resolved());
    }
  }
}
