using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using SQLite;

namespace pepperspray.SharedServices
{
  public class OfflineMessage
  {
    [PrimaryKey, AutoIncrement]
    public uint Id { get; set; }

    [Indexed]
    public uint SenderId { get; set; }

    [Indexed]
    public uint RecepientId { get; set; }

    public string Message { get; set; }
  }

  // Narrow projection used by status checks so queued message bodies are never
  // materialized when the caller only needs recipient identifiers.
  internal class OfflineMessageRecipient
  {
    public uint RecepientId { get; set; }
  }

  // Sender identity is projected with the queued body before the queue is
  // deleted, avoiding per-message lookups after the destructive read.
  internal class OfflineMessageDelivery
  {
    public uint SenderId { get; set; }
    public string SenderName { get; set; }
    public string Message { get; set; }
  }
}
