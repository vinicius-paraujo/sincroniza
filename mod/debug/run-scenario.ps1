# Starts the game with a scenario, waits for it to close and prints the report.
# Usage: ./run-scenario.ps1 -Scenario scenarios/smoke.json -Game "D:\Games\Hollow Knight\Hollow Knight.exe"
param(
    [Parameter(Mandatory = $true)] [string] $Scenario,
    [Parameter(Mandatory = $true)] [string] $Game,
    [int] $TimeoutSeconds = 300,
    [int] $Width = 640,
    [int] $Height = 360
)
$ErrorActionPreference = 'Stop'

$scenarioPath = (Resolve-Path $Scenario).Path
$report = [IO.Path]::ChangeExtension($scenarioPath, '.report.txt')
if (Test-Path $report) { Remove-Item $report }

$process = Start-Process -FilePath $Game -WorkingDirectory (Split-Path $Game) `
    -ArgumentList "-screen-fullscreen 0 -screen-width $Width -screen-height $Height --sincroniza-scenario=`"$scenarioPath`"" -PassThru

# The scenario has its own time limits; this one only guards against a game that never closes.
if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
    $process.Kill()
    throw "The game did not close within $TimeoutSeconds s."
}

if (-not (Test-Path $report)) { throw "The game closed without writing $report." }
Get-Content $report
