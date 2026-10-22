# Two copies stay in the session through a stall, then keep synchronising.
# -Case stall: both copies talk over 127.0.0.1 and the mod pauses HKMP's sends for 12 s in both directions.
# -Case tunnel: the second copy joins through the public address and the frpc service in WSL is stopped for
#   -OutageSeconds, which is the stall players actually hit. The service is left as it was found.
# -Case scene-host: the second copy hosts the room when both go silent for 8 s; the room moves to the first and
#   the second comes back as a client.
# -Case give-up: like tunnel, but frpc stays off for 140 s; the second copy must give up after two minutes and
#   return to the menu.
# -Case leave: the server goes silent towards the second copy, which presses Enter on the reconnection screen
#   and must reach the menu, leaving the session.
# -Case manual: like give-up, but frpc stays off for 115 s and a person clicks the button on the reconnection
#   screen before the two minutes are up; the copy must reach the menu.
# -Case three-players: needs -ThirdGame. The second copy hosts the room and the third is in it too; both go
#   silent, and the room must move to the first copy, the only one still answering.
# Usage: ./run-connection.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" [-Case tunnel]
param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [string] $ThirdGame,
    [ValidateSet('stall', 'tunnel', 'scene-host', 'give-up', 'leave', 'manual', 'three-players')]
    [string] $Case = 'stall',
    [int] $OutageSeconds = 0,
    [int] $TimeoutSeconds = 600
)
$ErrorActionPreference = 'Stop'
$Tunnel = $Case -eq 'tunnel' -or $Case -eq 'give-up' -or $Case -eq 'manual'
if ($OutageSeconds -eq 0) { $OutageSeconds = if ($Case -eq 'give-up') { 140 } elseif ($Case -eq 'manual') { 115 } else { 12 } }

function Set-Frpc([string] $command) {
    wsl -u root -e systemctl $command frpc | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "systemctl $command frpc failed." }
}

$copies = @(@{ Name = 'gog'; Game = $GogGame }, @{ Name = 'steam'; Game = $SteamGame })
if ($Case -eq 'three-players') {
    if (-not $ThirdGame) { throw 'The three-players case needs -ThirdGame.' }
    $copies += @{ Name = 'third'; Game = $ThirdGame }
}
$scenarios = Join-Path $PSScriptRoot 'scenarios'
$signals = Join-Path $scenarios 'targeting.signals'
if (Test-Path -LiteralPath $signals) {
    Get-ChildItem -LiteralPath $signals -File | Remove-Item
}
$logs = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Path $logs -Force | Out-Null
$processes = @()
$reports = @()
$prefix = if ($Case -eq 'stall') { 'connection' } else { "connection-$Case" }
$frpcWasActive = $false
$outageDone = -not $Tunnel

try {
    if ($Tunnel) {
        $frpcWasActive = (wsl -u root -e systemctl is-active frpc) -eq 'active'
        Set-Frpc 'start'
    }
    foreach ($copy in $copies) {
        $gamePath = (Resolve-Path -LiteralPath $copy.Game).Path
        $scenario = Join-Path $scenarios "$prefix-$($copy.Name).json"
        $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
        if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
        $reports += $report
        $log = Join-Path $logs "connection-$($copy.Name)-player.log"
        $arguments = "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" --sincroniza-scenario=`"$scenario`""
        $processes += Start-Process -FilePath $gamePath -WorkingDirectory (Split-Path $gamePath) `
            -WindowStyle Normal -ArgumentList $arguments -PassThru
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (@($processes | Where-Object { -not $_.HasExited }).Count -gt 0) {
        foreach ($report in $reports) {
            if ((Test-Path -LiteralPath $report) -and (Select-String -LiteralPath $report -Pattern '^Result: FAILED$|^Result: INVALID$' -Quiet)) {
                Get-Content -LiteralPath $report
                throw 'A connection scenario failed.'
            }
        }
        if (-not $outageDone -and (Test-Path -LiteralPath (Join-Path $signals 'connection-steam-ready'))) {
            Set-Frpc 'stop'
            Start-Sleep -Seconds $OutageSeconds
            Set-Frpc 'start'
            Set-Content -LiteralPath (Join-Path $signals 'tunnel-restored') -Value "frpc stopped for $OutageSeconds s"
            $outageDone = $true
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'The connection scenarios timed out.' }
        Start-Sleep -Milliseconds 500
    }

    foreach ($report in $reports) {
        if (-not (Test-Path -LiteralPath $report)) { throw "Missing report: $report" }
        Get-Content -LiteralPath $report
        if (-not (Select-String -LiteralPath $report -Pattern '^Result: PASSED$' -Quiet)) { throw 'A connection scenario did not pass.' }
    }
} finally {
    if ($Tunnel -and -not $frpcWasActive) { Set-Frpc 'stop' }
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}
