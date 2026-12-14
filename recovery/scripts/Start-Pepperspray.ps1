[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path,
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$ConfigPath = Join-Path $RepoRoot "peppersprayData\configuration.xml"
$ServerExe = Join-Path $RepoRoot ("pepperspray\bin\{0}\pepperspray.exe" -f $Configuration)

if (-not (Test-Path -LiteralPath $ConfigPath -PathType Leaf)) {
    throw "Runtime configuration is missing. Run .\recovery\scripts\Initialize-PeppersprayData.ps1 first."
}

if (-not (Test-Path -LiteralPath $ServerExe -PathType Leaf)) {
    throw "Server executable not found: $ServerExe. Build pepperspray\pepperspray.csproj first."
}

Write-Host "Starting Pepperspray from: $ServerExe"
Write-Host "Working directory: $RepoRoot"
Write-Host "Press Ctrl+C in this window to stop the server."

# Legacy paths are relative to the process working directory. Keep the
# repository root as the working directory while launching the built EXE.
Push-Location $RepoRoot
try {
    & $ServerExe
    $serverExitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($null -eq $serverExitCode) {
    $serverExitCode = 0
}

exit $serverExitCode
