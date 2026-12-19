param(
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [int] $TimeoutSeconds = 300,
    # The scenario pair: <Pair>-gog.json and <Pair>-steam.json, whose signals start with <SignalPrefix>.
    [string] $Pair = 'visuals-continuity',
    [string] $SignalPrefix = 'vc-'
)
$ErrorActionPreference = 'Stop'
if (Get-Process | Where-Object { $_.ProcessName -match '^(hollow_knight|Hollow Knight)$' }) {
    throw 'Close the running game copies before starting this scenario pair.'
}
$scenarios = Join-Path $PSScriptRoot 'scenarios'
$logs = Join-Path $PSScriptRoot 'logs'
New-Item -ItemType Directory -Force $logs | Out-Null
$signals = Join-Path $scenarios 'targeting.signals'
if (Test-Path -LiteralPath $signals) {
    Get-ChildItem -LiteralPath $signals -File -Filter "$SignalPrefix*" | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
}
foreach ($side in @('gog', 'steam')) {
    $report = Join-Path $scenarios "$Pair-$side.report.txt"
    if (Test-Path -LiteralPath $report) { Remove-Item -LiteralPath $report }
}
$processes = @()
$success = $false
try {
    foreach ($entry in @(@('gog', $GogGame), @('steam', $SteamGame))) {
        $side = $entry[0]
        $exe = (Resolve-Path -LiteralPath $entry[1]).Path
        $scenario = Join-Path $scenarios "$Pair-$side.json"
        $log = Join-Path $logs "$Pair-$side.log"
        $processes += Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Normal `
            -ArgumentList "-screen-fullscreen 0 -screen-width 640 -screen-height 360 -logFile `"$log`" --sincroniza-scenario=`"$scenario`"" -PassThru
    }
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        $reports = @('gog', 'steam') | ForEach-Object { Join-Path $scenarios "$Pair-$_.report.txt" }
        foreach ($report in $reports) {
            if ((Test-Path -LiteralPath $report) -and (Get-Content -LiteralPath $report -Raw) -match 'Result: (FAILED|INVALID)') {
                throw (Get-Content -LiteralPath $report -Raw)
            }
        }
        if ($processes[0].HasExited -and -not (Test-Path -LiteralPath $reports[0])) { throw 'GOG exited before writing its scenario report.' }
        if ($processes[1].HasExited -and -not (Test-Path -LiteralPath $reports[1])) { throw 'Steam exited before writing its scenario report.' }
        if (@($reports | Where-Object { Test-Path -LiteralPath $_ }).Count -eq 2) {
            $success = $true
            $reports | ForEach-Object { Get-Content -LiteralPath $_ }
            break
        }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $deadline)
    if (-not $success) { throw 'Visual scenario pair timed out; inspect the progress reports and separate Unity logs.' }
} finally {
    if (-not $success) {
        # Only these newly started processes belong to this runner.
        foreach ($process in $processes) { if (-not $process.HasExited) { $process.Kill() } }
    }
}
# Steam quits through its scenario. GOG hands control back with saving still disabled.
