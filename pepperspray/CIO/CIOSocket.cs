using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RSG;
using Serilog;

namespace pepperspray.CIO
{
  public class CIOSocket
  {
    public class EmptyPacketException : Exception { }

    public bool IsAlive => this.socket.Connected;
    public int ConnectionHash => this.socket.GetHashCode();

    public IPEndPoint Endpoint
    {
      get
      {
        try
        {
          return this.socket.RemoteEndPoint as IPEndPoint;
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }

        return null;
      }
    }

    private sealed class PendingWrite
    {
      internal readonly byte[] Buffer;
      internal readonly Promise<Nothing> Promise;
      internal int Offset;

      internal PendingWrite(byte[] buffer, Promise<Nothing> promise)
      {
        this.Buffer = buffer;
        this.Promise = promise;
        this.Offset = 0;
      }
    }

    private string name;
    private Socket socket;
    private const int MaximumQueuedWriteCount = 256;
    private const long MaximumQueuedWriteBytes = 1024 * 1024;

    private readonly object writeSync = new object();
    private readonly Queue<PendingWrite> writeQueue = new Queue<PendingWrite>();
    private long queuedWriteBytes;
    private bool writeInProgress;
    private bool isShutdown;

    public CIOSocket(string name, Socket socket)
    {
      this.name = name;
      this.socket = socket;
    }

    public IMultiPromise<byte[]> InputStream()
    {
      var promise = new MultiPromise<byte[]>();
      CIOReactor.Spawn(this.name + "_inputStreamOf" + this.ConnectionHash, true, () =>
      {
        // Release the wait handle when the stream completes or the reactor
        // exits exceptionally; every accepted socket otherwise retains one.
        using (var sync = new ManualResetEvent(false))
        {
          var run = true;

          Log.Debug("{server} starting input stream for {hash}", this.name, this.ConnectionHash);
          while (run)
          {
            sync.Reset();
            this.readPacket().Then(value =>
            {
              if (value.Count() == 0)
              {
                run = false;
                Log.Debug("{server} received empty response from {hash}, terminating.", this.name, this.ConnectionHash);
                promise.Reject(new EmptyPacketException());
              }
              else
              {
                promise.SingleResolve(value);
              }

              sync.Set();
            }).Catch(ex =>
            {
              Log.Debug("{server} readPacket() from {hash} rejected.", this.name, this.ConnectionHash);
              run = false;
              promise.Reject(ex);
              sync.Set();
            });

            sync.WaitOne();
          }
        }

        Log.Debug("{server} input stream for {hash} ended", this.name, this.ConnectionHash);
      }).Catch(ex =>
      {
        // A reactor-level failure must reach stream subscribers as well.
        // Logging alone leaves consumers waiting forever for another packet.
        Log.Error("{server} input stream for {hash} crashed ({exceptionType}), rejecting its promise",
          this.name, this.ConnectionHash, ex.GetType().Name);
        promise.Reject(ex);
      });

      return promise;
    }

    public IPromise<Nothing> Write(byte[] bytes)
    {
      var promise = new Promise<Nothing>();

      if (bytes == null)
      {
        promise.Reject(new ArgumentNullException(nameof(bytes)));
        return promise;
      }

      if (bytes.Length == 0)
      {
        promise.Resolve(new Nothing());
        return promise;
      }

      var shouldStartWrite = false;
      Exception rejection = null;

      lock (this.writeSync)
      {
        if (this.isShutdown)
        {
          rejection = new ObjectDisposedException(nameof(CIOSocket));
        }
        else if (bytes.Length > MaximumQueuedWriteBytes
          || this.writeQueue.Count >= MaximumQueuedWriteCount
          || this.queuedWriteBytes > MaximumQueuedWriteBytes - bytes.Length)
        {
          rejection = new InvalidOperationException("Outgoing socket write queue limit exceeded.");
        }
        else
        {
          this.writeQueue.Enqueue(new PendingWrite(bytes, promise));
          this.queuedWriteBytes += bytes.Length;
          if (!this.writeInProgress)
          {
            this.writeInProgress = true;
            shouldStartWrite = true;
          }
        }
      }

      if (rejection != null)
      {
        promise.Reject(rejection);
      }
      else if (shouldStartWrite)
      {
        this.BeginNextWrite();
      }

      return promise;
    }

    private void BeginNextWrite()
    {
      PendingWrite current = null;
      List<PendingWrite> rejectedWrites = null;

      lock (this.writeSync)
      {
        if (this.isShutdown)
        {
          rejectedWrites = this.DrainWriteQueue();
          this.writeInProgress = false;
        }
        else if (this.writeQueue.Count == 0)
        {
          this.writeInProgress = false;
          return;
        }
        else
        {
          current = this.writeQueue.Peek();
        }
      }

      if (rejectedWrites != null)
      {
        var exception = new ObjectDisposedException(nameof(CIOSocket));
        foreach (var pending in rejectedWrites)
        {
          pending.Promise.Reject(exception);
        }

        return;
      }

      try
      {
        // TCP is a byte stream: BeginSend may transmit only part of the buffer.
        // Keep one write active per socket and continue until this message is
        // completely sent before starting the next queued message.
        this.socket.BeginSend(
          current.Buffer,
          current.Offset,
          current.Buffer.Length - current.Offset,
          SocketFlags.None,
          new AsyncCallback(result =>
          {
            int bytesSent;
            try
            {
              bytesSent = this.socket.EndSend(result);
            }
            catch (Exception exception)
            {
              this.FailWrites(exception);
              return;
            }

            if (bytesSent <= 0)
            {
              this.FailWrites(new SocketException((int)SocketError.ConnectionReset));
              return;
            }

            var completed = false;
            lock (this.writeSync)
            {
              // There is only one active send operation, so the current item
              // must still be at the head of the queue.
              if (this.writeQueue.Count == 0 || !Object.ReferenceEquals(this.writeQueue.Peek(), current))
              {
                return;
              }

              current.Offset += bytesSent;
              this.queuedWriteBytes -= bytesSent;
              if (current.Offset >= current.Buffer.Length)
              {
                this.writeQueue.Dequeue();
                completed = true;
              }
            }

            if (completed)
            {
              current.Promise.Resolve(new Nothing());
            }

            this.BeginNextWrite();
          }),
          null
        );
      }
      catch (Exception exception)
      {
        this.FailWrites(exception);
      }
    }

    private void FailWrites(Exception exception)
    {
      List<PendingWrite> failedWrites;

      lock (this.writeSync)
      {
        this.isShutdown = true;
        failedWrites = this.DrainWriteQueue();
        this.writeInProgress = false;
      }

      this.CloseSocket();
      Log.Warning("Socket {server}/{hash} send queue failed with {exceptionType}", this.name, this.ConnectionHash, exception.GetType().Name);

      foreach (var pending in failedWrites)
      {
        pending.Promise.Reject(exception);
      }
    }

    private List<PendingWrite> DrainWriteQueue()
    {
      var pendingWrites = new List<PendingWrite>();
      while (this.writeQueue.Count > 0)
      {
        pendingWrites.Add(this.writeQueue.Dequeue());
      }

      this.queuedWriteBytes = 0;
      return pendingWrites;
    }

    public void Shutdown()
    {
      List<PendingWrite> pendingWrites;

      lock (this.writeSync)
      {
        if (this.isShutdown)
        {
          return;
        }

        this.isShutdown = true;
        pendingWrites = this.DrainWriteQueue();
        this.writeInProgress = false;
      }

      this.CloseSocket();

      var exception = new ObjectDisposedException(nameof(CIOSocket));
      foreach (var pending in pendingWrites)
      {
        pending.Promise.Reject(exception);
      }
    }

    private void CloseSocket()
    {
      try
      {
        this.socket.Shutdown(SocketShutdown.Both);
      }
      catch (Exception) { }

      try
      {
        this.socket.Close();
      }
      catch (Exception) { }
    }

    private IPromise<byte[]> readPacket()
    {
      var promise = new Promise<byte[]>();
      try
      {
        var messageBuffer = new byte[this.socket.ReceiveBufferSize];
        this.socket.BeginReceive(messageBuffer, 0, messageBuffer.Count(), 0, new AsyncCallback(res =>
        {
          try
          {
            var byteCount = this.socket.EndReceive(res);
            promise.Resolve(messageBuffer.Take(byteCount).ToArray());
          }
          catch (Exception e)
          {
            Log.Debug("{server} EndReceive failed with {exceptionType}", this.name, e.GetType().Name);
            promise.Reject(e);
          }
        }), null);
      }
      catch (Exception e)
      {
        Log.Debug("{server} BeginReceive failed with {exceptionType}", this.name, e.GetType().Name);
        promise.Reject(e);
      }

      return promise;
    }
  }
}
