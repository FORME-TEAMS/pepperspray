using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

using RSG;
using Serilog;
using pepperspray.SharedServices;

namespace pepperspray.CIO
{
  class CIOListener
  {
    private Socket listener;
    private readonly string name;
    private readonly object lifecycleSync = new object();
    private volatile bool stopped;

    public CIOListener(string name)
    {
      this.name = name;
    }

    public CIOListener Bind(IPAddress addr, int port)
    {
      lock (this.lifecycleSync)
      {
        if (this.listener != null)
        {
          throw new InvalidOperationException("Listener has already been bound.");
        }

        if (this.stopped)
        {
          throw new ObjectDisposedException(this.name);
        }

        Log.Information("Binding {server} to {addr}:{port}", name, addr, port);
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        try
        {
          socket.Bind(new IPEndPoint(addr, port));
          socket.Listen(100);
          this.listener = socket;
        }
        catch
        {
          socket.Dispose();
          throw;
        }

        return this;
      }
    }

    internal void Stop()
    {
      Socket socket;
      lock (this.lifecycleSync)
      {
        if (this.stopped)
        {
          return;
        }

        this.stopped = true;
        socket = this.listener;
        this.listener = null;
      }

      if (socket != null)
      {
        try
        {
          socket.Shutdown(SocketShutdown.Both);
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        finally
        {
          socket.Dispose();
        }
      }

      Log.Information("{server} TCP listener stop requested.", this.name);
    }

    public IMultiPromise<CIOSocket> Incoming()
    {
      Socket listeningSocket;
      lock (this.lifecycleSync)
      {
        if (this.stopped)
        {
          throw new ObjectDisposedException(this.name);
        }

        if (this.listener == null)
        {
          throw new InvalidOperationException("Listener must be bound before accepting connections.");
        }

        listeningSocket = this.listener;
      }

      var promise = new MultiPromise<CIOSocket>();
      CIOReactor.Spawn(this.name + "_incomingConnections", true, () =>
      {
        Log.Information("{server} listening for connections", this.name);
        using (var sync = new ManualResetEvent(false))
        {
          while (!this.stopped)
          {
            try
            {
              sync.Reset();
              listeningSocket.BeginAccept(new AsyncCallback(result =>
              {
                try
                {
                  var socket = listeningSocket.EndAccept(result);
                  if (this.stopped)
                  {
                    socket.Dispose();
                  }
                  else
                  {
                    var wrappedSocket = new CIOSocket(this.name, socket);
                    Log.Debug("{server} accepted connection {hash} from {ip}",
                      this.name, wrappedSocket.GetHashCode(), wrappedSocket.Endpoint);
                    promise.SingleResolve(wrappedSocket);
                  }
                }
                catch (ObjectDisposedException) when (this.stopped) { }
                catch (SocketException) when (this.stopped) { }
                catch (Exception exception)
                {
                  if (!this.stopped)
                  {
                    Log.Error("{server} end accept failed ({exceptionType})", this.name, exception.GetType().Name);
                  }
                }
                finally
                {
                  sync.Set();
                }
              }), null);

              sync.WaitOne();
            }
            catch (ObjectDisposedException) when (this.stopped)
            {
              break;
            }
            catch (SocketException) when (this.stopped)
            {
              break;
            }
            catch (Exception exception)
            {
              if (this.stopped)
              {
                break;
              }

              Log.Error("{server} begin accept failed ({exceptionType})", this.name, exception.GetType().Name);
              Thread.Sleep(100);
            }
          }
        }

        Log.Information("{server} TCP accept loop stopped.", this.name);
      }).Catch(exception =>
      {
        // Surface an unexpected reactor failure to accept-loop subscribers.
        // Without rejection, callers can wait forever for connections that
        // this listener can no longer accept.
        Log.Error("{server} TCP accept reactor crashed ({exceptionType}); rejecting incoming stream",
          this.name, exception.GetType().Name);
        promise.Reject(exception);
      });

      return promise;
    }
  }
}