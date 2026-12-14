[CmdletBinding()]
param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$DataRoot = Join-Path $RepoRoot "peppersprayData"
$DatabaseRoot = Join-Path $DataRoot "database"
$ConfigPath = Join-Path $DataRoot "configuration.xml"
$TemplatePath = Join-Path $PSScriptRoot "..\configuration.example.xml"

if (-not (Test-Path -LiteralPath $TemplatePath -PathType Leaf)) {
    throw "Configuration template not found: $TemplatePath"
}

New-Item -ItemType Directory -Path $DatabaseRoot -Force | Out-Null

if (Test-Path -LiteralPath $ConfigPath -PathType Leaf) {
    Write-Host "Existing configuration preserved: $ConfigPath" -ForegroundColor Yellow
}
else {
    $templateText = [System.IO.File]::ReadAllText($TemplatePath)
    $marker = "__GENERATE_TOKEN_SALT__"

    if (-not $templateText.Contains($marker)) {
        throw "The configuration template does not contain the expected token-salt marker."
    }

    $randomBytes = New-Object byte[] 32
    $randomGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $randomGenerator.GetBytes($randomBytes)
    }
    finally {
        $randomGenerator.Dispose()
    }

    $tokenSalt = -join ($randomBytes | ForEach-Object { $_.ToString("x2") })
    $configurationText = $templateText.Replace($marker, $tokenSalt)
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($ConfigPath, $configurationText, $encoding)
    Write-Host "Created local-test configuration: $ConfigPath" -ForegroundColor Green
}

# Parse and validate the resulting XML before reporting success.
$xml = New-Object System.Xml.XmlDocument
$xml.Load($ConfigPath)

$requiredNodes = @(
    "/configuration/chat-server/addr",
    "/configuration/chat-server/player-inactivity-timeout",
    "/configuration/chat-server/expel",
    "/configuration/chat-server/dangling-user-rooms",
    "/configuration/chat-server/chat-intermessage-intervals",
    "/configuration/rest-api-server/addr",
    "/configuration/rest-api-server/cross-origin",
    "/configuration/rest-api-server/currency",
    "/configuration/rest-api-server/worlds",
    "/configuration/rest-api-server/photos",
    "/configuration/rest-api-server/mail/smtp-server",
    "/configuration/rest-api-server/mail/credentials",
    "/configuration/rest-api-server/mail/sender",
    "/configuration/rest-api-server/sign-up",
    "/configuration/rest-api-server/statics-redirection",
    "/configuration/rest-api-server/recaptcha",
    "/configuration/login-server/addr",
    "/configuration/token"
)

foreach ($xpath in $requiredNodes) {
    if (-not $xml.SelectSingleNode($xpath)) {
        throw "Required configuration element is missing: $xpath"
    }
}

$tokenSalt = $xml.SelectSingleNode("/configuration/token").Attributes["salt"].Value
if ($tokenSalt -notmatch "^[0-9a-fA-F]{64}$") {
    throw "Token salt must be a generated 64-character hexadecimal value. Do not use the template marker or a public/shared value."
}

Write-Host ""
Write-Host "Pepperspray runtime data is prepared." -ForegroundColor Green
Write-Host "Configuration: $ConfigPath"
Write-Host "Database directory: $DatabaseRoot"
Write-Host "The SQLite file will be created by the server on first startup."
Write-Host "The default configuration binds server listeners to 127.0.0.1 only."
Write-Host "Mail credentials are placeholders; configure SMTP before testing email features."
Write-Host "No existing configuration or database files were overwritten."
