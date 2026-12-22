using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace pepperspray.ChatServer.Protocol
{
  internal class Message
  {
    internal enum MessageType
    {
      Event,
      Ping
    }

    internal MessageType Type;
    internal string name;
    internal object data;

    internal static Message Ping = new Message(MessageType.Ping);

    internal Message(MessageType type)
    {
      this.Type = type;
    }

    internal Message(string name, object data)
    {
      this.Type = MessageType.Event;
      this.name = name;
      this.data = data;
    }

    internal string DebugDescription()
    {
      if (this.Type == MessageType.Ping)
      {
        return "PING";
      }

      // Protocol payloads can contain session tokens, private messages and
      // other user data. Log only the payload shape, never its contents.
      var description = this.data == null ? "no payload" : this.data.GetType().Name;
      if (this.data is List<object> objectList)
      {
        description += ", items=" + objectList.Count;
      }
      else if (this.data is List<string> stringList)
      {
        description += ", items=" + stringList.Count;
      }
      else if (this.data is Dictionary<string, string> stringDictionary)
      {
        description += ", fields=" + stringDictionary.Count;
      }
      else if (this.data is Dictionary<string, object> objectDictionary)
      {
        description += ", fields=" + objectDictionary.Count;
      }

      // Event names are peer-controlled protocol data. Keep diagnostics bounded
      // and single-line so malformed clients cannot inject log lines or create
      // oversized log entries through an arbitrary event name.
      var eventName = this.name ?? "unknown";
      var safeName = new StringBuilder(Math.Min(eventName.Length, 64));
      var nameLength = Math.Min(eventName.Length, 64);
      for (var i = 0; i < nameLength; i++)
      {
        var character = eventName[i];
        safeName.Append(Char.IsControl(character) ? '?' : character);
      }

      if (eventName.Length > 64)
      {
        safeName.Append("...");
      }

      return String.Format("{0} ({1})", safeName, description);
    }
  }
}
