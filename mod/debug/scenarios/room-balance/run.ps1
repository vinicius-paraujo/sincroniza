# Runs the cases given, one after the other, each with its copies of the game at once.
param([string[]] $Cases, [string] $GogGame, [string] $SteamGame, [string] $ThirdGame, [int] $TimeoutSeconds = 280)
$runner = Join-Path $PSScriptRoot '..\..\run-scenario.ps1'
$games = @{ gog = $GogGame; steam = $SteamGame; third = $ThirdGame }
foreach ($case in $Cases) {
    if (Get-Process | Where-Object { $_.ProcessName -match '^(hollow_knight|Hollow Knight)$' }) { throw 'A game is already running.' }
    $folder = Join-Path $PSScriptRoot $case
    Get-ChildItem (Join-Path $folder 'targeting.signals') -File -ErrorAction SilentlyContinue | Remove-Item
    $jobs = 'gog', 'steam', 'third' | Where-Object { Test-Path (Join-Path $folder "$_.json") } | ForEach-Object {
        Start-Job -Name $_ { param($r, $s, $g, $t) & $r -Scenario $s -Game $g -TimeoutSeconds $t } -ArgumentList $runner, (Join-Path $folder "$_.json"), $games[$_], $TimeoutSeconds
    }
    Wait-Job $jobs | Out-Null
    foreach ($job in $jobs) { "== $case $($job.Name)"; Receive-Job $job -ErrorAction Continue; Remove-Job $job }
}
