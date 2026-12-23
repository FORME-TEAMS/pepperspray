using System;
using pepperspray.ChatServer.Shell;

static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException("FAIL: " + name);

    Console.WriteLine("PASS: " + name);
}

Check(AdminCommandParsing.TryParseInt32("0", out var zero) && zero == 0,
    "zero currency adjustment parses");
Check(AdminCommandParsing.TryParseInt32("2147483647", out var maximum) && maximum == Int32.MaxValue,
    "Int32 maximum parses");
Check(AdminCommandParsing.TryParseInt32("-2147483648", out var minimum) && minimum == Int32.MinValue,
    "Int32 minimum parses");
Check(AdminCommandParsing.TryParseInt32("  +42  ", out var spaced) && spaced == 42,
    "legacy integer whitespace and sign format is preserved");
Check(!AdminCommandParsing.TryParseInt32("2147483648", out _),
    "positive Int32 overflow is rejected as invalid input");
Check(!AdminCommandParsing.TryParseInt32("-2147483649", out _),
    "negative Int32 overflow is rejected as invalid input");
Check(!AdminCommandParsing.TryParseInt32("not-a-number", out _),
    "malformed currency amount is rejected");
Check(!AdminCommandParsing.TryParseInt32(null, out _),
    "missing currency amount is rejected");

Check(AdminCommandParsing.TryParseRoomIdentifier(" room-123 ", out var roomId) && roomId == "room-123",
    "room identifier is trimmed before lookup");
Check(AdminCommandParsing.TryParseRoomIdentifier(new string('r', 128), out _),
    "maximum-length room identifier is accepted");
Check(!AdminCommandParsing.TryParseRoomIdentifier(new string('r', 129), out _),
    "oversized room identifier is rejected");
Check(!AdminCommandParsing.TryParseRoomIdentifier("   ", out _),
    "blank room identifier is rejected");
Check(!AdminCommandParsing.TryParseRoomIdentifier(null, out _),
    "missing room identifier is rejected");

Console.WriteLine("RESULT: PASS — administrative currency and room identifier parsing boundaries.");
