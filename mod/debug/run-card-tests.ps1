param(
    [Parameter(Mandatory = $true)] [string] $Manifest,
    [Parameter(Mandatory = $true)] [string] $GogGame,
    [Parameter(Mandatory = $true)] [string] $SteamGame,
    [string] $ThirdGame,
    [switch] $KeepAll,
    # Small windows keep two copies light; captures for sharing use 1920x1080 without a border.
    [int] $Width = 640,
    [int] $Height = 360,
    [switch] $Borderless
)
$ErrorActionPreference = 'Stop'
$manifestPath = (Resolve-Path -LiteralPath $Manifest).Path
$spec = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$base = Split-Path $manifestPath
$run = Join-Path $PSScriptRoot ("logs\cards\" + $spec.card + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $run | Out-Null
$sides = @('gog', 'steam')
if ($ThirdGame) { $sides += 'third' }
$games = @{ gog = $GogGame; steam = $SteamGame; third = $ThirdGame }
$processes = @{}
$results = [System.Collections.Generic.List[object]]::new()
$completed = $false
$manual = $false

function Read-Status($side) {
    $path = Join-Path $run "$side\status.json"
    if (Test-Path -LiteralPath $path) {
        try { return Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json } catch { return $null }
    }
}
function Request-Case($side, $ticket, $scenario, $cancel = $false) {
    $path = Join-Path $run "$side\request.json"
    $request = @{ Ticket = $ticket; Scenario = $scenario; Cancel = $cancel; CreatedUtc = [DateTime]::UtcNow.ToString('O') }
    $request | ConvertTo-Json | Set-Content -LiteralPath "$path.tmp" -Encoding UTF8
    # The session may hold request.json open while reading it, so the replace is retried briefly.
    for ($try = 1; ; $try++) {
        try { Move-Item -LiteralPath "$path.tmp" -Destination $path -Force -ErrorAction Stop; break }
        catch { if ($try -ge 20) { throw }; Start-Sleep -Milliseconds 250 }
    }
}
# The session enforces each step's own timeout; this deadline only catches a session that stops answering,
# so it is the longest side's total step budget plus a margin for the case reset and the report.
function Get-CaseDeadlineSeconds($scenarios) {
    $defaultStepSeconds = 30
    $marginSeconds = 60
    $longest = 0
    foreach ($scenario in $scenarios) {
        $steps = (Get-Content -LiteralPath $scenario -Raw -Encoding UTF8 | ConvertFrom-Json).steps
        $total = 0
        foreach ($step in $steps) {
            $total += $(if ($null -ne $step.timeoutSeconds) { [double]$step.timeoutSeconds } else { $defaultStepSeconds })
        }
        $longest = [Math]::Max($longest, $total)
    }
    return $longest + $marginSeconds
}
function Save-Checklist {
    $results | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $run 'results.json') -Encoding UTF8
    $lines = @("# $($spec.card)", '', '| Case | GOG | Steam | Third | Result |', '|---|---|---|---|---|')
    foreach ($entry in $results) { $lines += "| $($entry.Case) | $($entry.Gog) | $($entry.Steam) | $($entry.Third) | $($entry.Result) |" }
    $lines | Set-Content -LiteralPath (Join-Path $run 'checklist.md') -Encoding UTF8
}
if (Get-Process | Where-Object { $_.ProcessName -match '^(hollow_knight|Hollow Knight)$' }) {
    throw 'A game is already running; no process was closed or replaced.'
}
try {
    foreach ($side in $sides) {
        $exe = (Resolve-Path -LiteralPath $games[$side]).Path
        $folder = Join-Path $run $side
        New-Item -ItemType Directory -Force -Path $folder | Out-Null
        $log = Join-Path $run "$side.log"
        Write-Output "Opening $side for automated card tests: $exe (${Width}x$Height, 30 FPS)."
        $window = if ($Borderless) { ' -popupwindow' } else { '' }
        $processes[$side] = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Normal `
            -ArgumentList "-screen-fullscreen 0 -screen-width $Width -screen-height $Height$window -logFile `"$log`" --sincroniza-session=`"$folder`"" -PassThru
    }
    $deadline = (Get-Date).AddSeconds(240)
    while (@($sides | Where-Object { (Read-Status $_).State -ne 'READY' }).Count -gt 0) {
        if ((Get-Date) -gt $deadline) { throw 'The debug sessions did not become ready.' }
        Start-Sleep -Seconds 1
    }
    foreach ($case in $spec.cases) {
        $ticket = $case.id
        Write-Output "Running $ticket in the existing processes."
        $scenarios = @{}
        foreach ($side in $sides) {
            $scenarios[$side] = (Resolve-Path -LiteralPath (Join-Path $base $case.$side)).Path
            Request-Case $side $ticket $scenarios[$side]
        }
        $deadline = (Get-Date).AddSeconds((Get-CaseDeadlineSeconds $scenarios.Values))
        $states = @{}
        do {
            foreach ($side in $sides) {
                $status = Read-Status $side
                if ($status.Ticket -eq $ticket) { $states[$side] = $status.State }
                if ($processes[$side].HasExited) { throw "$side exited during $ticket." }
            }
            if (@($sides | Where-Object { $states[$_] -in @('FAILED', 'INCONCLUSIVE', 'INVALID', 'CANCELLED') }).Count -gt 0) { break }
            if (@($sides | Where-Object { $states[$_] -ne 'PASSED' }).Count -eq 0) { break }
            Start-Sleep -Seconds 1
        } while ((Get-Date) -lt $deadline)
        foreach ($side in $sides) {
            if ($states[$side] -notin @('PASSED', 'FAILED', 'INCONCLUSIVE', 'INVALID', 'CANCELLED')) {
                Request-Case $side "$ticket-cancel" $null $true
                $states[$side] = 'CANCELLED'
            }
        }
        foreach ($side in $sides) {
            $status = Read-Status $side
            if ($status.Report -and (Test-Path -LiteralPath $status.Report) -and (Get-Content -LiteralPath $status.Report -Raw -Encoding UTF8) -match 'Manual input detected') { $manual = $true }
        }
        # A failure on one copy outranks a peer's invalid setup; a cancelled peer says nothing about the case.
        $failed = @($sides | Where-Object { $states[$_] -in @('FAILED', 'INVALID') }).Count -gt 0
        $inconclusive = @($sides | Where-Object { $states[$_] -eq 'INCONCLUSIVE' }).Count -gt 0
        $passed = @($sides | Where-Object { $states[$_] -ne 'PASSED' }).Count -eq 0
        $results.Add([pscustomobject]@{ Case = $ticket; Gog = $states.gog; Steam = $states.steam; Third = $states.third; Result = $(if ($manual) { 'MANUAL' } elseif ($passed) { 'PASS' } elseif ($inconclusive -and -not $failed) { 'INCONCLUSIVE' } else { 'FAIL' }) })
        Save-Checklist
        Write-Output "$ticket : $($results[-1].Result)"
        if ($manual) { break }
        # Cancellation is consumed by Update before another case resets the session and reloads the save.
        Start-Sleep -Seconds 2
    }
    foreach ($case in $spec.cases) {
        if ($case.id -notin $results.Case) { $results.Add([pscustomobject]@{ Case = $case.id; Gog = 'NOT RUN'; Steam = 'NOT RUN'; Result = 'MANUAL' }) }
    }
    Save-Checklist
    $completed = $true
    Write-Output "Checklist: $(Join-Path $run 'checklist.md')"
    if ($KeepAll) {
        # Inspection is opt-in; by default a finished battery frees the machine at once.
        Write-Output "The copies remain open for inspection. Close them to end this runner."
        while (@($processes.Values | Where-Object { -not $_.HasExited }).Count -gt 0) { Start-Sleep -Seconds 2 }
    }
} catch {
    foreach ($case in $spec.cases) {
        if ($case.id -notin $results.Case) {
            $results.Add([pscustomobject]@{ Case = $case.id; Gog = 'NOT RUN'; Steam = 'NOT RUN'; Result = 'BLOCKED' })
        }
    }
    Save-Checklist
    throw
} finally {
    # These processes were created here. Existing user games are never stopped.
    foreach ($side in $processes.Keys) {
        $process = $processes[$side]
        if (-not $process.HasExited) { $process.Kill() }
        # The next battery refuses to start while any game process still exists.
        $process.WaitForExit(15000) | Out-Null
    }
}
