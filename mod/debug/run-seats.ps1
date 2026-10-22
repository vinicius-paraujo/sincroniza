# Two copies check bench seat entry from both sides and while joining the session.
# Usage: ./run-seats.ps1 -GogGame "<GOG executable>" -SteamGame "<Steam executable>" -Case entry
param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [string] $ThirdGame,
    [int] $TimeoutSeconds = 600,
    [ValidateSet('entry', 'rejoin', 'rejoin-delayed')]
    [string] $Case = 'entry'
)
$ErrorActionPreference = 'Stop'

$copies = @(@{ Name = 'gog'; Game = $GogGame }, @{ Name = 'steam'; Game = $SteamGame })
if ($Case -like 'rejoin*') {
    if (-not $ThirdGame) { throw 'The rejoin case needs -ThirdGame.' }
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
        $scenario = Join-Path $scenarios "seats-$Case-$($copy.Name).json"
        $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
        if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
        $reports += $report
        $log = Join-Path $logs "seats-$($copy.Name)-player.log"
        $arguments = "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" --sincroniza-scenario=`"$scenario`""
        $processes += Start-Process -FilePath $gamePath -WorkingDirectory (Split-Path $gamePath) `
            -WindowStyle Normal -ArgumentList $arguments -PassThru
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (@($processes | Where-Object { -not $_.HasExited }).Count -gt 0) {
        foreach ($report in $reports) {
            if ((Test-Path -LiteralPath $report) -and (Select-String -LiteralPath $report -Pattern '^Result: FAILED$|^Result: INVALID$' -Quiet)) {
                Get-Content -LiteralPath $report
                throw 'A bench seat scenario failed.'
            }
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'The world scenarios timed out.' }
        Start-Sleep -Milliseconds 500
    }

    foreach ($report in $reports) {
        if (-not (Test-Path -LiteralPath $report)) { throw "Missing report: $report" }
        Get-Content -LiteralPath $report
        if (-not (Select-String -LiteralPath $report -Pattern '^Result: PASSED$' -Quiet)) { throw 'A bench seat scenario did not pass.' }
    }

} finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}
