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
    private volatile bool stopped;

    public CIOListener(string name)
    {
      this.name = name;
    }

    public CIOListener Bind(IPAddress addr, int port)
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
      this.listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
      try
      {
        this.listener.Bind(new IPEndPoint(addr, port));
        this.listener.Listen(100);
      }
      catch
      {
        this.listener.Dispose();
        this.listener = null;
        throw;
      }

      return this;
    }

    internal void Stop()
    {
      if (this.stopped)
      {
        return;
      }

      this.stopped = true;
      var socket = this.listener;
      this.listener = null;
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
      if (this.listener == null)
      {
        throw new InvalidOperationException("Listener must be bound before accepting connections.");
      }

      var promise = new MultiPromise<CIOSocket>();
      var listeningSocket = this.listener;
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
                    Log.Error("{server} end accept caught: {exception}", this.name, exception);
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

              Log.Error("{server} begin accept caught exception: {exception}", this.name, exception);
              Thread.Sleep(100);
            }
          }
        }

        Log.Information("{server} TCP accept loop stopped.", this.name);
      });

      return promise;
    }
  }
}