<#
.SYNOPSIS
  Runs every smoke-test flag against a built RingRunners OSR player and prints a pass/fail table.
.EXAMPLE
  .\tools\run-smoke-tests.ps1
  .\tools\run-smoke-tests.ps1 -Exe "Builds\RingRunners OSR\RingRunners OSR.exe" -Only titan,orbital
.NOTES
  Needs an existing Windows build (RingRunners OSR > Build Windows Game in Unity). A test passes
  when the player exits with code 0. Logs go to tools\smoke-logs\<flag>.log.
  Ground handling records ground-handling.json in the verification folder printed in its log.
  Copy a measured pre-refactor result to tools\baselines\ground-handling.json to enable comparison.
  Add new flags to $Flags below when a new smoke test is added.
#>
param(
    [string]$Exe = (Join-Path $PSScriptRoot "..\Builds\RingRunners OSR\RingRunners OSR.exe"),
    [string[]]$Only = @(),          # substring filters, e.g. -Only dome,vesper
    [int]$TimeoutSeconds = 600
)

$Flags = @(
    "-blackshore-smoke", "-blackshore-arcade-smoke",
    "-red-meridian-smoke", "-red-meridian-arcade-smoke",
    "-breakwater-trial-smoke", "-breakwater-arcade-smoke",
    "-kestrel-trial-smoke", "-kestrel-arcade-smoke",
    "-switchyard-trial-smoke", "-switchyard-arcade-smoke",
    "-titan-championship-smoke", "-titan-cup-smoke", "-titan-modified-smoke", "-titan-impact-smoke",
    "-titan-circuit-smoke", "-titan-solo-smoke",
    "-orbital-championship-smoke", "-orbital-cup-smoke", "-orbital-modified-smoke", "-orbital-impact-smoke",
    "-orbital-circuit-smoke", "-orbital-solo-smoke",
    "-combined-championship-smoke", "-titan-championship-smoke -mixed-schedule-smoke",
    "-antigrav-championship-smoke", "-ground-championship-smoke",
    "-ground-trial-smoke", "-ringward-dome-smoke", "-kraken-dome-smoke", "-gp-circuits-smoke", "-dunehammer-smoke", "-dunehammer-drive-smoke",
    "-dunehammer-drive-smoke -offroad-course selk-drop", "-dunehammer-drive-smoke -offroad-course ligeia-knot",
    "-dunehammer-drive-smoke -offroad-course hotei-ring", "-dunehammer-drive-smoke -offroad-course xanadu-traverse",
    "-dunehammer-drive-smoke -offroad-course belet-crossing",
    "-dunehammer-smoke -offroad-course selk-drop", "-dunehammer-smoke -offroad-course ligeia-knot",
    "-dunehammer-smoke -offroad-course hotei-ring", "-dunehammer-smoke -offroad-course xanadu-traverse",
    "-dunehammer-smoke -offroad-course belet-crossing",
    "-wheel-contact-smoke", "-ground-roll-smoke", "-ground-bike-smoke",
    "-ground-handling-smoke", "-ground-slide-smoke", "-ground-class-smoke", "-bike-arcade-smoke", "-rival-pace-smoke", "-proving-ground-smoke",
    "-vesper-city-smoke", "-vesper-bike-smoke",
    "-trial-menu-smoke",
    "-front-end-smoke"
)

if (-not (Test-Path $Exe)) {
    Write-Error "Player not found: $Exe. Build it first (RingRunners OSR > Build Windows Game) or pass -Exe."
    exit 2
}
if ($Only.Count -gt 0) {
    $Flags = $Flags | Where-Object { $f = $_; ($Only | Where-Object { $f -like "*$_*" }).Count -gt 0 }
}

$logDir = Join-Path $PSScriptRoot "smoke-logs"
New-Item -ItemType Directory -Force $logDir | Out-Null
$results = @()
foreach ($flag in $Flags) {
    # An offroad course flag logs under the course's name: dunehammer-drive-smoke-selk-drop.log
    $log = Join-Path $logDir ((($flag -replace "\s+-offroad-course\s+","-") -replace "\s.*$","").TrimStart("-") + ".log")
    $extra = @()
    if ($flag -in "-ground-handling-smoke", "-ground-slide-smoke", "-ground-class-smoke", "-bike-arcade-smoke", "-rival-pace-smoke") {
        $extra = @("-nographics")
    }
    if ($flag -eq "-ground-handling-smoke") {
        $baseline = Join-Path $PSScriptRoot "baselines\ground-handling.json"
        if (Test-Path -LiteralPath $baseline -PathType Leaf) {
            $baselinePath = (Resolve-Path -LiteralPath $baseline).Path
            $extra += @("-ground-handling-baseline", "`"$baselinePath`"")
        }
    }
    if ($flag -eq "-trial-menu-smoke") {
        # Needs both course records saved by earlier sessions in one shared folder.
        $shared = Join-Path ([IO.Path]::GetTempPath()) ("BurnWindowVerification\menu-" + [guid]::NewGuid().ToString("N"))
        foreach ($seed in "-blackshore-smoke", "-red-meridian-smoke") {
            $sp = Start-Process -FilePath $Exe -ArgumentList @("-batchmode", "-logFile", "`"$(Join-Path $logDir ('seed' + $seed + '.log'))`"", $seed, "-trial-verification-folder", "`"$shared`"") -PassThru -WindowStyle Hidden
            if (-not $sp.WaitForExit($TimeoutSeconds * 1000)) { $sp.Kill() }
        }
        $extra = @("-trial-verification-folder", "`"$shared`"")
    }
    Write-Host "Running $flag ..." -NoNewline
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $Exe -ArgumentList (@("-batchmode", "-logFile", "`"$log`"") + ($flag -split "\s+") + $extra) -PassThru -WindowStyle Hidden
    if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
        $p.Kill(); $status = "TIMEOUT"
    } elseif ($p.ExitCode -eq 0) { $status = "PASS" } else { $status = "FAIL ($($p.ExitCode))" }
    $sw.Stop()
    Write-Host " $status"
    $results += [pscustomobject]@{ Flag = $flag; Result = $status; Seconds = [int]$sw.Elapsed.TotalSeconds }
}

$results | Format-Table -AutoSize
$bad = @($results | Where-Object { $_.Result -ne "PASS" })
Write-Host "$($results.Count - $bad.Count) of $($results.Count) passed."
if ($bad.Count -gt 0) { exit 1 }
