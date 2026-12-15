[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path,
    [ValidateRange(1, 60)]
    [int]$TimeoutSeconds = 5
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$configPath = Join-Path $RepoRoot "peppersprayData\configuration.xml"
if (-not (Test-Path -LiteralPath $configPath -PathType Leaf)) {
    throw "Runtime configuration is missing. Run .\recovery\scripts\Initialize-PeppersprayData.ps1 first."
}

[xml]$config = Get-Content -LiteralPath $configPath -Raw

$endpoints = @(
    @{
        Name = "Chat"
        Node = $config.SelectSingleNode("/configuration/chat-server/addr")
    },
    @{
        Name = "REST"
        Node = $config.SelectSingleNode("/configuration/rest-api-server/addr")
    },
    @{
        Name = "Login"
        Node = $config.SelectSingleNode("/configuration/login-server/addr")
    }
)

foreach ($endpoint in $endpoints) {
    if ($null -eq $endpoint.Node) {
        throw "Missing configuration node for the $($endpoint.Name) listener."
    }

    $address = $endpoint.Node.GetAttribute("ip")
    $portText = $endpoint.Node.GetAttribute("port")
    $port = 0

    if ($address -ne "127.0.0.1") {
        throw "Refusing a non-loopback smoke test: $($endpoint.Name) is configured for '$address'."
    }

    if (-not [int]::TryParse($portText, [ref]$port) -or $port -lt 1 -or $port -gt 65535) {
        throw "Invalid TCP port for the $($endpoint.Name) listener: '$portText'."
    }

    $endpoint.Port = $port
}

function Test-TcpListener {
    param(
        [string]$Name,
        [int]$Port,
        [int]$Timeout
    )

    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $connectTask = $client.ConnectAsync("127.0.0.1", $Port)
        if (-not $connectTask.Wait([TimeSpan]::FromSeconds($Timeout))) {
            throw "Timed out after $Timeout seconds."
        }

        $null = $connectTask.GetAwaiter().GetResult()
        if (-not $client.Connected) {
            throw "The TCP connection was not established."
        }

        Write-Host ("PASS  {0} TCP listener on 127.0.0.1:{1}" -f $Name, $Port) -ForegroundColor Green
    }
    catch {
        throw ("FAIL  {0} TCP listener on 127.0.0.1:{1}: {2}" -f $Name, $Port, $_.Exception.Message)
    }
    finally {
        $client.Dispose()
    }
}

Write-Host "Pepperspray loopback smoke test" -ForegroundColor Cyan
Write-Host "This checks listener availability only; it does not authenticate a game client."

Test-TcpListener -Name "Chat" -Port $endpoints[0].Port -Timeout $TimeoutSeconds
Test-TcpListener -Name "Login" -Port $endpoints[2].Port -Timeout $TimeoutSeconds

$healthUri = "http://127.0.0.1:{0}/health" -f $endpoints[1].Port
try {
    $response = Invoke-WebRequest -Uri $healthUri -Method Get -UseBasicParsing -TimeoutSec $TimeoutSeconds
    if ([int]$response.StatusCode -ne 200 -or $response.Content.Trim() -ne "ok") {
        throw "Unexpected health response: HTTP $($response.StatusCode), body '$($response.Content)'."
    }

    Write-Host ("PASS  REST health endpoint {0}" -f $healthUri) -ForegroundColor Green
}
catch {
    throw ("FAIL  REST health endpoint {0}: {1}" -f $healthUri, $_.Exception.Message)
}

Write-Host ""
Write-Host "PASS - all three loopback listeners are reachable."
Write-Host "This is not a MariaDB, login-protocol, room, chat or client-compatibility test."
