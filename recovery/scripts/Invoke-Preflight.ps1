[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
)

$ErrorActionPreference = "Stop"
$checks = New-Object System.Collections.Generic.List[object]

function Add-Check {
    param(
        [string]$Name,
        [string]$Status,
        [string]$Details
    )

    $checks.Add([pscustomobject]@{
        Status  = $Status
        Check   = $Name
        Details = $Details
    })
}

function Get-CommandVersion {
    param(
        [string]$CommandName,
        [string[]]$Arguments
    )

    $command = Get-Command $CommandName -ErrorAction SilentlyContinue
    if (-not $command) {
        return $null
    }

    try {
        $output = & $command.Source @Arguments 2>&1
        if ($LASTEXITCODE -ne 0) {
            return "$CommandName found; version command returned exit code $LASTEXITCODE"
        }

        return (($output | Select-Object -First 3) -join " ").Trim()
    }
    catch {
        return "$CommandName found; unable to read version: $($_.Exception.Message)"
    }
}

$requiredPaths = @(
    @{ Name = "Visual Studio solution"; Path = "pepperspray.sln" },
    @{ Name = "Main server project"; Path = "pepperspray\pepperspray.csproj" },
    @{ Name = "Client plugin project"; Path = "peppersprayPlugin\peppersprayPlugin.csproj" },
    @{ Name = "Socket.IO proxy entry point"; Path = "pepperspraySocketIOProxy\app.js" },
    @{ Name = "Proxy package manifest"; Path = "pepperspraySocketIOProxy\package.json" },
    @{ Name = "Proxy lockfile"; Path = "pepperspraySocketIOProxy\package-lock.json" },
    @{ Name = "NuGet package manifest"; Path = "pepperspray\packages.config" },
    @{ Name = "Windows sample configuration"; Path = "recovery\configuration.example.xml" },
    @{ Name = "Runtime data initializer"; Path = "recovery\scripts\Initialize-PeppersprayData.ps1" },
    @{ Name = "Windows server launcher"; Path = "recovery\scripts\Start-Pepperspray.ps1" },
    @{ Name = "Windows proxy launcher"; Path = "recovery\scripts\Start-PeppersprayProxy.ps1" },
    @{ Name = "Loopback server smoke test"; Path = "recovery\scripts\Test-PeppersprayLocal.ps1" }
)

foreach ($item in $requiredPaths) {
    $fullPath = Join-Path $RepoRoot $item.Path
    if (Test-Path -LiteralPath $fullPath) {
        Add-Check $item.Name "PRESENT" $item.Path
    }
    else {
        Add-Check $item.Name "MISSING" $item.Path
    }
}

# These are runtime inputs expected by the legacy entry point/database layer.
$runtimePaths = @(
    @{ Name = "Runtime XML configuration"; Path = "peppersprayData\configuration.xml" },
    @{ Name = "SQLite data directory"; Path = "peppersprayData\database" }
)

foreach ($item in $runtimePaths) {
    $fullPath = Join-Path $RepoRoot $item.Path
    if (Test-Path -LiteralPath $fullPath) {
        Add-Check $item.Name "PRESENT" $item.Path
    }
    else {
        Add-Check $item.Name "NOT YET PRESENT" $item.Path
    }
}

# Resolve every declared HintPath in legacy C# projects. This is read-only.
$projectFiles = Get-ChildItem -LiteralPath $RepoRoot -Recurse -Filter "*.csproj" -File
foreach ($projectFile in $projectFiles) {
    try {
        [xml]$projectXml = Get-Content -LiteralPath $projectFile.FullName -Raw
        $references = $projectXml.SelectNodes("//*[local-name()='Reference']")

        foreach ($reference in $references) {
            $hintNode = $reference.SelectSingleNode("./*[local-name()='HintPath']")
            if (-not $hintNode) {
                continue
            }

            $hintPath = $hintNode.InnerText.Trim()
            if ([System.IO.Path]::IsPathRooted($hintPath)) {
                $resolvedPath = $hintPath
            }
            else {
                $resolvedPath = [System.IO.Path]::GetFullPath((Join-Path $projectFile.DirectoryName $hintPath))
            }

            if (Test-Path -LiteralPath $resolvedPath) {
                Add-Check "Reference: $($reference.Include)" "PRESENT" $resolvedPath
            }
            else {
                Add-Check "Reference: $($reference.Include)" "MISSING" "$($projectFile.Name) -> $hintPath"
            }
        }
    }
    catch {
        Add-Check "Parse project: $($projectFile.Name)" "ERROR" $_.Exception.Message
    }
}

if ($env:OS -eq "Windows_NT") {
    Add-Check "Operating system" "SUPPORTED" (Get-CimInstance Win32_OperatingSystem).Caption
}
else {
    Add-Check "Operating system" "UNSUPPORTED" "Pepperspray server build and runtime are supported on Windows only."
}

Add-Check "Windows PowerShell" "AVAILABLE" $PSVersionTable.PSVersion.ToString()

$gitBranch = Get-CommandVersion "git" @("-C", $RepoRoot, "rev-parse", "--abbrev-ref", "HEAD")
if ($gitBranch) {
    Add-Check "Git branch" "INFO" $gitBranch
}
else {
    Add-Check "Git" "NOT FOUND" "Install Git for Windows and reopen PowerShell."
}

$msbuildVersion = Get-CommandVersion "msbuild" @("-version", "-nologo")
if ($msbuildVersion) {
    Add-Check "MSBuild" "AVAILABLE" $msbuildVersion
}
else {
    Add-Check "MSBuild" "NOT FOUND" "Install Visual Studio 2022 / Build Tools with Desktop development with .NET."
}

$nodeVersion = Get-CommandVersion "node" @("--version")
if ($nodeVersion) {
    Add-Check "Node.js" "AVAILABLE" $nodeVersion
}
else {
    Add-Check "Node.js" "NOT FOUND" "Install a Node.js version after checking the legacy proxy dependency requirements."
}

$npmVersion = Get-CommandVersion "npm" @("--version")
if ($npmVersion) {
    Add-Check "npm" "AVAILABLE" $npmVersion
}
else {
    Add-Check "npm" "NOT FOUND" "npm is normally installed with Node.js."
}

$nugetVersion = Get-CommandVersion "nuget" @("help")
if ($nugetVersion) {
    Add-Check "NuGet CLI" "AVAILABLE" $nugetVersion
}
else {
    Add-Check "NuGet CLI" "NOT FOUND" "Use Visual Studio NuGet Package Restore or install nuget.exe."
}

Write-Host ""
Write-Host "Pepperspray Windows preflight (read-only)" -ForegroundColor Cyan
Write-Host "Repository: $RepoRoot"
Write-Host ""
$checks | Format-Table -Wrap -AutoSize

$missing = @($checks | Where-Object { $_.Status -in @("MISSING", "NOT FOUND", "ERROR", "UNSUPPORTED") })
$notReady = @($checks | Where-Object { $_.Status -eq "NOT YET PRESENT" })

Write-Host ""
Write-Host ("Checks: {0}; missing/error: {1}; runtime inputs not yet present: {2}" -f $checks.Count, $missing.Count, $notReady.Count)

if ($missing.Count -gt 0) {
    Write-Host "Preflight found missing prerequisites or references. This is expected before the first setup; review each item." -ForegroundColor Yellow
    exit 2
}

Write-Host "Preflight completed. This does not compile or start the server." -ForegroundColor Green
exit 0
