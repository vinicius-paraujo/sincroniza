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
# Stays RUNNING in the checklist if this runner is itself stopped from outside, so a battery cut short by the
# runner's own end reads differently from one whose game was closed.
$runnerState = 'RUNNING'
$stoppedBy = $null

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
# Why a copy ended before the runner closed it:
# CLOSED  - the game was asked to quit (its window, Alt+F4 or the menu); the debug session leaves exit.json.
# CRASHED - Unity's crash handler wrote to the log, or the process ended with a Windows exception code
#           (0xC0000000 to 0xCFFFFFFF, such as 0xC0000005 for an access violation; a kill from outside gives -1).
# KILLED  - anything else: the process was ended from outside, such as the Task Manager's Details tab.
function Get-ExitCause($side) {
    $process = $processes[$side]
    $code = $process.ExitCode
    if (Test-Path -LiteralPath (Join-Path $run "$side\exit.json")) { return [pscustomobject]@{ Cause = 'CLOSED'; Detail = "$side was closed in the game (window, Alt+F4 or menu)" } }
    $log = Join-Path $run "$side.log"
    $crashed = (Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern 'Crash!!!' -SimpleMatch -Quiet)
    $exception = $null -ne $code -and ($code -band 0xF0000000) -eq 0xC0000000
    if ($crashed -or $exception) { return [pscustomobject]@{ Cause = 'CRASHED'; Detail = "$side crashed (exit code $code)" } }
    return [pscustomobject]@{ Cause = 'KILLED'; Detail = "$side was ended from outside the game (exit code $code)" }
}
function Find-ExitedSide {
    foreach ($side in $sides) { if ($processes[$side].HasExited) { return $side } }
}
function Save-Checklist {
    $results | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $run 'results.json') -Encoding UTF8
    $lines = @("# $($spec.card)", '', "Runner: $runnerState", '', '| Case | GOG | Steam | Third | Result |', '|---|---|---|---|---|')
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
        # Without an open handle Windows PowerShell reports no exit code once the process is gone.
        $null = $processes[$side].Handle
    }
    $deadline = (Get-Date).AddSeconds(240)
    while (@($sides | Where-Object { (Read-Status $_).State -ne 'READY' }).Count -gt 0) {
        $exited = Find-ExitedSide
        if ($exited) { $stoppedBy = Get-ExitCause $exited; $stoppedBy | Add-Member Ticket $null; break }
        if ((Get-Date) -gt $deadline) { throw 'The debug sessions did not become ready.' }
        Start-Sleep -Seconds 1
    }
    foreach ($case in $spec.cases) {
        if ($stoppedBy) { break }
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
            }
            $exited = Find-ExitedSide
            if ($exited) { $stoppedBy = Get-ExitCause $exited; $stoppedBy | Add-Member Ticket $ticket; break }
            if (@($sides | Where-Object { $states[$_] -in @('FAILED', 'INCONCLUSIVE', 'INVALID', 'CANCELLED') }).Count -gt 0) { break }
            if (@($sides | Where-Object { $states[$_] -ne 'PASSED' }).Count -eq 0) { break }
            Start-Sleep -Seconds 1
        } while ((Get-Date) -lt $deadline)
        foreach ($side in $sides) {
            if ($processes[$side].HasExited) { $states[$side] = (Get-ExitCause $side).Cause; continue }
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
        # A copy that ended says nothing about the case it was running; its cause names the result instead.
        $results.Add([pscustomobject]@{ Case = $ticket; Gog = $states.gog; Steam = $states.steam; Third = $states.third; Result = $(if ($stoppedBy) { $stoppedBy.Cause } elseif ($manual) { 'MANUAL' } elseif ($passed) { 'PASS' } elseif ($inconclusive -and -not $failed) { 'INCONCLUSIVE' } else { 'FAIL' }) })
        Save-Checklist
        Write-Output "$ticket : $($results[-1].Result)"
        if ($manual -or $stoppedBy) { break }
        # Cancellation is consumed by Update before another case resets the session and reloads the save.
        Start-Sleep -Seconds 2
    }
    $notRun = if ($stoppedBy) { 'NOT RUN' } else { 'MANUAL' }
    foreach ($case in $spec.cases) {
        if ($case.id -notin $results.Case) { $results.Add([pscustomobject]@{ Case = $case.id; Gog = 'NOT RUN'; Steam = 'NOT RUN'; Result = $notRun }) }
    }
    if ($stoppedBy) {
        $during = if ($stoppedBy.Ticket) { "during $($stoppedBy.Ticket)" } else { 'before the first case' }
        $runnerState = "STOPPED - $($stoppedBy.Detail) $during"
        Write-Output $runnerState
    } else { $runnerState = 'FINISHED' }
    Save-Checklist
    $completed = $true
    Write-Output "Checklist: $(Join-Path $run 'checklist.md')"
    if ($KeepAll) {
        # Inspection is opt-in; by default a finished battery frees the machine at once.
        Write-Output "The copies remain open for inspection. Close them to end this runner."
        while (@($processes.Values | Where-Object { -not $_.HasExited }).Count -gt 0) { Start-Sleep -Seconds 2 }
    }
} catch {
    $runnerState = "ERROR - $($_.Exception.Message)"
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
