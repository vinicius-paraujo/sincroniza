param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [string] $ThirdGame,
    [int] $TimeoutSeconds = 600,
    [ValidateSet('shared', 'bank', 'join-death', 'shop', 'death', 'death-spikes', 'death-delay', 'reply-disconnect')]
    [string] $Case = 'shared'
)
$ErrorActionPreference = 'Stop'

$copies = @(@{ Name = 'gog'; Game = $GogGame }, @{ Name = 'steam'; Game = $SteamGame })
if ($Case -eq 'join-death') {
    if (-not $ThirdGame) { throw 'The join-death case needs -ThirdGame.' }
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
        $scenario = Join-Path $scenarios "wallet-$Case-$($copy.Name).json"
        $report = [IO.Path]::ChangeExtension($scenario, '.report.txt')
        if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
        $reports += $report
        $log = Join-Path $logs "wallet-$($copy.Name)-player.log"
        $arguments = "-screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile `"$log`" --sincroniza-scenario=`"$scenario`""
        $processes += Start-Process -FilePath $gamePath -WorkingDirectory (Split-Path $gamePath) `
            -WindowStyle Normal -ArgumentList $arguments -PassThru
    }

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (@($processes | Where-Object { -not $_.HasExited }).Count -gt 0) {
        foreach ($report in $reports) {
            if ((Test-Path -LiteralPath $report) -and (Select-String -LiteralPath $report -Pattern '^Result: FAILED$|^Result: INVALID$' -Quiet)) {
                Get-Content -LiteralPath $report
                throw 'A wallet scenario failed.'
            }
        }
        if ([DateTime]::UtcNow -gt $deadline) { throw 'The wallet scenarios timed out.' }
        Start-Sleep -Milliseconds 500
    }

    foreach ($report in $reports) {
        if (-not (Test-Path -LiteralPath $report)) { throw "Missing report: $report" }
        Get-Content -LiteralPath $report
        if (-not (Select-String -LiteralPath $report -Pattern '^Result: PASSED$' -Quiet)) { throw 'A wallet scenario did not pass.' }
    }
    if ($Case -eq 'shared') {
        $accepted = @($reports | ForEach-Object { Select-String -LiteralPath $_ -Pattern 'native dialogue payment of 600.*accepted True' })
        if ($accepted.Count -ne 1) { throw 'Exactly one native payment must execute when the two purchases compete.' }
    }
} finally {
    foreach ($process in $processes) {
        if (-not $process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
}


