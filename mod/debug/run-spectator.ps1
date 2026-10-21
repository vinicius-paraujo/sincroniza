param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    # A third copy, needed by the cases where a spectator switches between two living players.
    [string] $ThirdGame,
    [int] $TimeoutSeconds = 600,
    [ValidateSet('fight', 'all-dead', 'disconnect', 'bosses', 'delayed-target', 'switch-death', 'switch-disconnect')]
    [string] $Case = 'fight'
)
$ErrorActionPreference = 'Stop'

$copies = @(@{ Name = 'gog'; Game = $GogGame }, @{ Name = 'steam'; Game = $SteamGame })
if ($Case -like 'switch-*') {
    if (-not $ThirdGame) { throw "The $Case case needs -ThirdGame." }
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

try {
    foreach ($copy in $copies) {
        $gamePath = (Resolve-Path -LiteralPath $copy.Game).Path
        $scenario = Join-Path $scenarios "spectator-$Case-$($copy.Name).json"
        $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
        if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
        $reports += $report
        $log = Join-Path $logs "spectator-$($copy.Name)-player.log"
        $arguments = "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" --sincroniza-scenario=`"$scenario`""
        $processes += Start-Process -FilePath $gamePath -WorkingDirectory (Split-Path $gamePath) `
            -WindowStyle Normal -ArgumentList $arguments -PassThru
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (@($processes | Where-Object { -not $_.HasExited }).Count -gt 0) {
        foreach ($report in $reports) {
            if ((Test-Path -LiteralPath $report) -and (Select-String -LiteralPath $report -Pattern '^Result: FAILED$|^Result: INVALID$' -Quiet)) {
                Get-Content -LiteralPath $report
                throw 'A spectator scenario failed.'
            }
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'The spectator scenarios timed out.' }
        Start-Sleep -Milliseconds 500
    }

    foreach ($report in $reports) {
        if (-not (Test-Path -LiteralPath $report)) { throw "Missing report: $report" }
        Get-Content -LiteralPath $report
        if (-not (Select-String -LiteralPath $report -Pattern '^Result: PASSED$' -Quiet)) { throw 'A spectator scenario did not pass.' }
    }
} finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}

