[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$ProxyRoot = Join-Path $RepoRoot "pepperspraySocketIOProxy"
$EntryPoint = Join-Path $ProxyRoot "app.js"

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw "Node.js is not installed or node.exe is not on PATH."
}

if (-not (Test-Path -LiteralPath $EntryPoint -PathType Leaf)) {
    throw "Socket.IO proxy entry point not found: $EntryPoint"
}

$requiredModules = @("socket.io", "winston")
foreach ($moduleName in $requiredModules) {
    $modulePath = Join-Path $ProxyRoot ("node_modules\{0}" -f $moduleName)
    if (-not (Test-Path -LiteralPath $modulePath -PathType Container)) {
        throw "Node module '$moduleName' is missing. Run 'npm ci' in $ProxyRoot first."
    }
}

# Keep the proxy private by default. Existing process-level values are respected.
$defaults = @(
    @{ Name = "PEPPERSPRAY_SERVER_ADDRESS"; Value = "127.0.0.1" },
    @{ Name = "PEPPERSPRAY_CHAT_PORT"; Value = "8081" },
    @{ Name = "PEPPERSPRAY_PROXY_BIND_ADDRESS"; Value = "127.0.0.1" },
    @{ Name = "PEPPERSPRAY_PROXY_PORT"; Value = "3002" }
)

$previousValues = @{}
foreach ($item in $defaults) {
    $previousValues[$item.Name] = [System.Environment]::GetEnvironmentVariable($item.Name, "Process")
    if ([string]::IsNullOrWhiteSpace($previousValues[$item.Name])) {
        [System.Environment]::SetEnvironmentVariable($item.Name, $item.Value, "Process")
    }
}

$proxyExitCode = 0
Write-Host "Starting Pepperspray Socket.IO proxy on Windows."
Write-Host "Default bind: 127.0.0.1:3002; chat target: 127.0.0.1:8081."
Write-Host "Press Ctrl+C in this window to stop the proxy."

Push-Location $ProxyRoot
try {
    & node .\app.js
    $proxyExitCode = $LASTEXITCODE
}
finally {
    Pop-Location
    foreach ($item in $defaults) {
        [System.Environment]::SetEnvironmentVariable($item.Name, $previousValues[$item.Name], "Process")
    }
}

exit $proxyExitCode
