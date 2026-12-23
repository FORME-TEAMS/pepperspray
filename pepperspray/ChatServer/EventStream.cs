using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Net;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Protocol;
using ThreeDXChat.Networking;
using ThreeDXChat.Networking.NodeNet;
using ThreeDXChat.Networking.BinarySerialization;
using ThreeDXChat.Networking.Tcp;

namespace pepperspray.ChatServer
{
  internal class EventStream
  {
    internal bool IsConnectionAlive => this.socket.IsAlive;
    internal int ConnectionHash => this.socket.ConnectionHash;
    internal string ConnectionEndpoint => String.Format("{0}:{1}", this.socket.Endpoint?.Address, this.socket.Endpoint?.Port);
    internal DateTime LastCommunicationDate;

    private CIOSocket socket;
    private byte[] slidingBuffer;
    private const int SlidingBufferLimit = 65534;

    // Bound gameplay event dispatch per connection while allowing short bursts.
    // Ping frames remain exempt so normal keep-alive traffic is unaffected.
    private const double EventBurstCapacity = 120;
    private const double EventRefillPerSecond = 20;
    private double availableEventTokens = EventBurstCapacity;
    private long lastEventTokenTimestamp = Stopwatch.GetTimestamp();

    private bool TryConsumeEventToken()
    {
      var now = Stopwatch.GetTimestamp();
      var elapsedSeconds = (now - this.lastEventTokenTimestamp) / (double)Stopwatch.Frequency;
      this.lastEventTokenTimestamp = now;

      this.availableEventTokens = Math.Min(
        EventBurstCapacity,
        this.availableEventTokens + Math.Max(0, elapsedSeconds) * EventRefillPerSecond);

      if (this.availableEventTokens < 1)
      {
        return false;
      }

      this.availableEventTokens -= 1;
      return true;
    }

    internal EventStream(CIOSocket socket)
    {
      this.socket = socket;
      this.slidingBuffer = new byte[0];
    }

    internal IPromise<Nothing> Terminate()
    {
      try
      {
        Log.Debug("Terminating connection {hash}/{endpoint}", this.ConnectionHash, this.ConnectionEndpoint);
        this.socket.Shutdown();
      }
      catch (Exception) {}

      return Nothing.Resolved();
    }

    internal IPromise<Nothing> Write(Message outEvent)
    {
#if DEBUG
      Log.Verbose("=> {sender} {message}", this.ConnectionHash, outEvent.DebugDescription());
#endif

      return this.socket.Write(Parser.SerializeMessage(outEvent));
    }

    internal IMultiPromise<Message> Stream()
    {
      var promise = new MultiPromise<Message>();
      Log.Debug("Starting event stream for {hash}", this.ConnectionHash);
      this.socket.InputStream().SingleThen(bytes =>
      {
        var originalCount = this.slidingBuffer.Length;
        if (bytes.Length > EventStream.SlidingBufferLimit - originalCount)
        {
          Log.Warning("EventStream {hash} rejected input exceeding the {buffer_limit}-byte buffer limit.",
            this.ConnectionHash, EventStream.SlidingBufferLimit);
          this.slidingBuffer = new byte[0];
          promise.Reject(new InvalidDataException("Incoming protocol buffer limit exceeded."));
          return;
        }

        Array.Resize(ref this.slidingBuffer, originalCount + bytes.Length);
        Array.Copy(bytes, 0, this.slidingBuffer, originalCount, bytes.Length);

        while (this.slidingBuffer.Count() > 0)
        {
          int seekTo = 0;
          int newCount = this.slidingBuffer.Count();

          Message ev;
          try
          {
            ev = Parser.ParseMessage(this.slidingBuffer, seekTo, out seekTo);
            if (ev != null && ev.Type == Message.MessageType.Event && !this.TryConsumeEventToken())
            {
              Log.Warning("EventStream {hash} rejected gameplay event traffic above the per-connection rate limit.", this.ConnectionHash);
              this.slidingBuffer = new byte[0];
              promise.Reject(new InvalidDataException("Incoming gameplay event rate limit exceeded."));
              return;
            }

            if (ev != null)
            {
              this.LastCommunicationDate = DateTime.Now;
            }
          }
          catch (Parser.ParseException)
          {
            Log.Warning("EventStream {hash} rejected a malformed protocol frame and is terminating the input stream.", this.ConnectionHash);
            this.slidingBuffer = new byte[0];
            promise.Reject(new InvalidDataException("Malformed incoming protocol frame."));
            return;
          }

          if (ev != null && ev.Type == Message.MessageType.Event)
          {
            promise.SingleResolve(ev);
          }

          if (seekTo != 0)
          {
            newCount = this.slidingBuffer.Count() - seekTo;
            Array.Copy(this.slidingBuffer, seekTo, this.slidingBuffer, 0, newCount);
            Array.Resize(ref this.slidingBuffer, newCount);
          }

          if (newCount > EventStream.SlidingBufferLimit)
          {
            Log.Warning("EventStream {hash} exceeded buffer limit: {total_bytes} total bytes", this.ConnectionHash, newCount);
            promise.Reject(new Exception("Sliding buffer limit exceeded."));
            break;
          }

          if (seekTo == 0)
          {
            Log.Verbose("{hash} failed to parse event, total {total_bytes} in bufffer", this.ConnectionHash, this.slidingBuffer.Count());
            break;
          }
        }
      })
      .Then(_ =>
      {
        promise.Resolve(null);
      })
      .Catch(exception => {
        if (exception is CIOSocket.EmptyPacketException)
        {
          promise.Resolve(null);
        } 
        else
        {
          promise.Reject(exception);
        }
      });

      return promise;
    }
  }
}
