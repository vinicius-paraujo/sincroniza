# Runs the missing-settings card with the HKMP settings file as asked, and always puts the player's own file back.
# Every copy on the machine shares that file, so it is missing for the players who enter too; only the host's counts,
# since the server tells the others how the session works.
param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [Parameter(Mandatory = $true)] [string] $ThirdGame,
    [ValidateSet('kept', 'deleted')] [string] $Settings = 'deleted'
)
$ErrorActionPreference = 'Stop'
if (Get-Process | Where-Object { $_.ProcessName -match '^(hollow_knight|Hollow Knight)$' }) { throw 'A game is already running.' }
$folder = Join-Path $env:USERPROFILE 'AppData\LocalLow\Team Cherry\Hollow Knight'
$names = 'HkmpMod.GlobalSettings.json', 'HkmpMod.GlobalSettings.json.bak'
$keep = Join-Path $folder ('Sincroniza Backups\hkmp-settings-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $keep | Out-Null
$hashes = @{}
foreach ($name in $names) {
    $path = Join-Path $folder $name
    if (-not (Test-Path -LiteralPath $path)) { continue }
    Copy-Item -LiteralPath $path -Destination $keep
    $hashes[$name] = (Get-FileHash -LiteralPath $path).Hash
    if ((Get-FileHash -LiteralPath (Join-Path $keep $name)).Hash -ne $hashes[$name]) { throw "The copy of $name does not match." }
}
if (-not $hashes[$names[0]]) { throw 'There is no settings file to keep.' }
try {
    # Only the file itself goes, as a player would delete it; its .bak stays.
    if ($Settings -eq 'deleted') { Remove-Item -LiteralPath (Join-Path $folder $names[0]) }
    Write-Output "Settings file $Settings; present now: $(Test-Path -LiteralPath (Join-Path $folder $names[0]))"
    & (Join-Path $PSScriptRoot 'run-card-tests.ps1') -Manifest (Join-Path $PSScriptRoot 'scenarios\missing-settings\card.json') -GogGame $GogGame -SteamGame $SteamGame -ThirdGame $ThirdGame
} finally {
    $after = Join-Path $folder $names[0]
    if (Test-Path -LiteralPath $after) {
        $value = (Get-Content -LiteralPath $after -Raw -Encoding UTF8 | ConvertFrom-Json).FullSynchronisation
        Write-Output "Settings file after the run: FullSynchronisation = $value"
    } else { Write-Output 'Settings file after the run: absent' }
    foreach ($name in $hashes.Keys) {
        $path = Join-Path $folder $name
        Copy-Item -LiteralPath (Join-Path $keep $name) -Destination $path -Force
        Write-Output "$name restored: $((Get-FileHash -LiteralPath $path).Hash -eq $hashes[$name])"
    }
}
