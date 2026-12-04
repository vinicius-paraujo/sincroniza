# Two copies stay in the session through a stall, then keep synchronising.
# -Case stall: both copies talk over 127.0.0.1 and the mod pauses HKMP's sends for 12 s in both directions.
# -Case expired: only the second copy goes silent, for 40 s, past the drop deadline, while the host keeps talking; the
#   server ends the session and the second copy must enter again as a new player.
# -Case lost-answer: the host goes silent towards the second copy for 8 s; the server accepts the second copy's
#   attempt to take its session back, but the answer is lost and the copy falls silent, so the session expires and
#   the retry enters as a new player, which must see the host in its room again.
# -Case lost-answer-tunnel: like lost-answer, in Tutorial_01, with the second copy joining through the public address
#   and the frpc process left running.
# -Case tunnel: the second copy joins through the public address and the frpc process that publishes the game port
#   is stopped for -OutageSeconds, which is the stall players actually hit. frpc is left as it was found.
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
# -Case vanish: the runner kills the second copy without notice once it is in the room, while the host keeps
#   sending to the closed port. The reopened copy must take the place of the silent session at once, and the host must
#   log no failure of its network loop.
# -Case vanish-tunnel: like vanish, but the second copy joins and returns through the public address and frpc.
# The tunnel cases need -FrpcExe and -FrpcConfig: the frpc executable and the configuration whose proxy publishes the
# game port. The runner reads nothing from that configuration; it only stops and starts the process that runs it.
# Usage: ./run-connection.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" [-Case tunnel
#   -FrpcExe "<frpc.exe>" -FrpcConfig "<frpc.toml>"]
param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [string] $ThirdGame,
    [ValidateSet('stall', 'expired', 'lost-answer', 'lost-answer-tunnel', 'tunnel', 'scene-host', 'give-up', 'leave', 'manual', 'three-players', 'vanish', 'vanish-tunnel')]
    [string] $Case = 'stall',
    [int] $OutageSeconds = 0,
    [int] $TimeoutSeconds = 600,
    [string] $FrpcExe,
    [string] $FrpcConfig
)
$ErrorActionPreference = 'Stop'
$Tunnel = $Case -eq 'tunnel' -or $Case -eq 'vanish-tunnel' -or $Case -eq 'give-up' -or $Case -eq 'manual'
if ($OutageSeconds -eq 0) { $OutageSeconds = if ($Case -eq 'give-up') { 140 } elseif ($Case -eq 'manual') { 115 } else { 12 } }
if ($Tunnel) {
    if (-not $FrpcExe -or -not $FrpcConfig) { throw "The $Case case needs -FrpcExe and -FrpcConfig." }
    $FrpcExe = (Resolve-Path -LiteralPath $FrpcExe).Path
    $FrpcConfig = (Resolve-Path -LiteralPath $FrpcConfig).Path
}

# The frpc processes that run the given configuration, found by its full path on their command line, so another
# frpc on the same machine with a configuration of the same name is never touched.
function Get-Frpc {
    @(Get-CimInstance Win32_Process -Filter "Name = 'frpc.exe'" | Where-Object {
        $_.CommandLine -and $_.CommandLine.IndexOf($FrpcConfig, [StringComparison]::OrdinalIgnoreCase) -ge 0
    })
}

function Set-Frpc([string] $command) {
    $running = Get-Frpc
    if ($command -eq 'stop') {
        foreach ($process in $running) { Stop-Process -Id $process.ProcessId -Force }
        return
    }
    if ($running.Count -gt 0) { return }
    # Started from the configuration's folder, so the relative paths in it, such as the log, resolve as by hand.
    Start-Process -FilePath $FrpcExe -ArgumentList '-c', "`"$FrpcConfig`"" -WorkingDirectory (Split-Path $FrpcConfig) `
        -WindowStyle Hidden | Out-Null
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    while ((Get-Frpc).Count -eq 0) {
        if ([DateTime]::UtcNow -gt $deadline) { throw 'frpc did not start.' }
        Start-Sleep -Milliseconds 250
    }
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
$outageDone = -not $Tunnel -or $Case -eq 'vanish-tunnel'
$vanishDone = $Case -notlike 'vanish*'

try {
    if ($Tunnel) {
        $frpcWasActive = (Get-Frpc).Count -gt 0
        Set-Frpc 'start'
    }
    foreach ($copy in $copies) {
        $gamePath = (Resolve-Path -LiteralPath $copy.Game).Path
        $scenario = Join-Path $scenarios "$prefix-$($copy.Name).json"
        $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
        if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
        # The vanishing copy is killed, so only the copy that reopens it writes a report.
        if (-not ($Case -like 'vanish*' -and $copy.Name -eq 'steam')) { $reports += $report }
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
        if (-not $vanishDone -and (Test-Path -LiteralPath (Join-Path $signals 'connection-steam-ready'))) {
            $processes[1].Kill()
            $processes[1].WaitForExit()
            Start-Sleep -Seconds 15
            $gamePath = (Resolve-Path -LiteralPath $SteamGame).Path
            $scenario = Join-Path $scenarios "connection-$Case-steam-return.json"
            $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
            if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
            $reports += $report
            $log = Join-Path $logs 'connection-steam-return-player.log'
            $arguments = "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" --sincroniza-scenario=`"$scenario`""
            $processes += Start-Process -FilePath $gamePath -WorkingDirectory (Split-Path $gamePath) `
                -WindowStyle Normal -ArgumentList $arguments -PassThru
            # The host signalled once, before this copy existed, and a join ignores signals older than its process.
            # The host is still up, so the signal is raised again for the reopened copy.
            Start-Sleep -Seconds 2
            Set-Content -LiteralPath (Join-Path ([IO.Path]::GetTempPath()) 'sincroniza-debug-host-ready') -Value ([DateTime]::UtcNow.ToString('O'))
            $vanishDone = $true
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'The connection scenarios timed out.' }
        Start-Sleep -Milliseconds 500
    }

    foreach ($report in $reports) {
        if (-not (Test-Path -LiteralPath $report)) { throw "Missing report: $report" }
        Get-Content -LiteralPath $report
        if (-not (Select-String -LiteralPath $report -Pattern '^Result: PASSED$' -Quiet)) { throw 'A connection scenario did not pass.' }
    }
    if ($Case -like 'vanish*') {
        # HKMP writes to each copy's own mod log; the Unity log does not have its lines.
        $hostLog = Join-Path (Split-Path (Resolve-Path -LiteralPath $GogGame).Path) 'ModLog-copy.txt'
        $loopFailures = Select-String -LiteralPath $hostLog -Pattern 'network loop failed|network loop stopped' -SimpleMatch:$false
        if ($loopFailures) { $loopFailures | ForEach-Object { $_.Line }; throw 'The host network loop failed.' }
    }
} finally {
    if ($Tunnel -and -not $frpcWasActive) { Set-Frpc 'stop' }
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}
