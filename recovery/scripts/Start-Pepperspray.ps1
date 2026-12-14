[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path,
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$ConfigPath = Join-Path $RepoRoot "peppersprayData\configuration.xml"
$ServerDll = Join-Path $RepoRoot ("pepperspray\bin\{0}\net8.0-windows\pepperspray.dll" -f $Configuration)

if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) {
    throw "Runtime configuration is missing. Run .\recovery\scripts\Initialize-PeppersprayData.ps1 first."
}

if (-not (Test-Path -LiteralPath $ServerDll -PathType Leaf)) {
    throw " .NET 8 server assembly not found: $ServerDll. Build pepperspray\pepperspray.net8.csproj first."
}

$requiredDatabaseVariables = @(
    "PEPPERSPRAY_DB_NAME",
    "PEPPERSPRAY_DB_USER",
    "PEPPERSPRAY_DB_PASSWORD"
)

$missingDatabaseVariables = @(
    $requiredDatabaseVariables | Where-Object {
        [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_, "Process"))
    }
)

if ($missingDatabaseVariables.Count -gt 0) {
    throw ("Set the required MariaDB process environment variables before starting Pepperspray: " + ($missingDatabaseVariables -join ", "))
}

$dotnet = Get-Command "dotnet" -ErrorAction Stop
$serverExitCode = 0

Write-Host "Starting Pepperspray .NET 8 from: $ServerDll"
Write-Host "Working directory: $RepoRoot"
Write-Host "MariaDB host: $(if ($env:PEPPERSPRAY_DB_HOST) { $env:PEPPERSPRAY_DB_HOST } else { '127.0.0.1' })"
Write-Host "MariaDB port: $(if ($env:PEPPERSPRAY_DB_PORT) { $env:PEPPERSPRAY_DB_PORT } else { '3306' })"
Write-Host "Database: $env:PEPPERSPRAY_DB_NAME"
Write-Host "Press Ctrl+C in this window to stop the server."

# Configuration is resolved relative to the repository root. Debug builds
# also force all three server listeners and the CORS address to loopback.
Push-Location $RepoRoot
try {
    & $dotnet.Source $ServerDll
    $serverExitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

exit $serverExitCode
