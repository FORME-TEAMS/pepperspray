using System;
using System.Collections.Generic;
using pepperspray.ChatServer.Protocol;
using pepperspray.SharedServices;

static void Check(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException("FAIL: " + name);

    Console.WriteLine("PASS: " + name);
}

static void ExpectParseFailure(byte[] bytes, int seekPosition, string name)
{
    try
    {
        Parser.ParseMessage(bytes, seekPosition, out _);
    }
    catch (Parser.ParseException)
    {
        Console.WriteLine("PASS: " + name);
        return;
    }

    throw new InvalidOperationException("FAIL: " + name);
}

LegacyAssemblyResolver.Configure();

const string sessionToken = "private-session-token-should-not-appear";
const string passwordHash = "private-password-hash-should-not-appear";
const string privateText = "private-message-body-should-not-appear";

var loginMessage = new Message("login", new List<object>
{
    "test-user",
    sessionToken,
    passwordHash
});
var loginDescription = loginMessage.DebugDescription();
Check(loginDescription.Contains("items=3"), "login payload shape is retained");
Check(!loginDescription.Contains(sessionToken) && !loginDescription.Contains(passwordHash),
    "login tokens and password hashes are redacted");

var privateMessage = new Message("private", new List<string>
{
    "recipient",
    privateText
});
var privateDescription = privateMessage.DebugDescription();
Check(privateDescription.Contains("items=2"), "private message payload shape is retained");
Check(!privateDescription.Contains(privateText), "private message body is redacted");

var tokenMap = new Message("session", new Dictionary<string, string>
{
    { "token", sessionToken }
});
var tokenDescription = tokenMap.DebugDescription();
Check(tokenDescription.Contains("fields=1"), "dictionary payload shape is retained");
Check(!tokenDescription.Contains(sessionToken), "dictionary token values are redacted");

Check(Message.Ping.DebugDescription() == "PING", "ping debug description remains unchanged");

// Exercise the production parser and serializer linked directly from the server source.
var serialized = Parser.SerializeMessage(
    new Message("protocol-roundtrip", new List<object> { "payload-probe" }));
Check(serialized != null && serialized.Length > 0, "valid event serializes to a non-empty TCP frame");

var parsed = Parser.ParseMessage(serialized, 0, out var consumed);
Check(parsed != null && parsed.Type == Message.MessageType.Event,
    "valid TCP frame parses as an event");
Check(parsed.name == "protocol-roundtrip", "event name survives parser round-trip");
Check(parsed.data is List<object> values && values.Count == 1 && Equals(values[0], "payload-probe"),
    "event payload survives parser round-trip");
Check(consumed == serialized.Length, "parser reports the exact consumed frame length");

var incomplete = new byte[serialized.Length - 1];
Array.Copy(serialized, incomplete, incomplete.Length);
var incompleteResult = Parser.ParseMessage(incomplete, 0, out var incompleteSeek);
Check(incompleteResult == null && incompleteSeek == 0,
    "incomplete TCP frame is retained for the next receive rather than consumed");

ExpectParseFailure(null, 0, "null input buffer is rejected");
ExpectParseFailure(Array.Empty<byte>(), -1, "negative parser offset is rejected");
ExpectParseFailure(new byte[1], 2, "parser offset beyond buffer length is rejected");

Console.WriteLine("RESULT: PASS — protocol redaction, valid framing round-trip, incomplete-frame retention, and invalid parser arguments.");
