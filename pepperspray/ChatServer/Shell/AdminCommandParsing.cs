using System;

namespace pepperspray.ChatServer.Shell
{
  /// <summary>
  /// Shared, side-effect-free parsing for administrative command arguments.
  /// </summary>
  internal static class AdminCommandParsing
  {
    internal static bool TryParseInt32(string value, out int result)
    {
      return Int32.TryParse(value, out result);
    }
  }
}
