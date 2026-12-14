using System;
using System.Collections.Generic;
using pepperspray.ChatServer.Protocol;

static void Check(bool condition, string name)
{
    if (!condition)
    {
        throw new InvalidOperationException("FAIL: " + name);
    }

    Console.WriteLine("PASS: " + name);
}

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
Console.WriteLine("RESULT: PASS — protocol debug descriptions redact payload contents.");
