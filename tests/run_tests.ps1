$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$srcDir = Join-Path $root "src"
$installerExe = Join-Path $root "ResourceMonitor_JAWS_Kurulum.exe"
$workDir = Join-Path $root "tests\sandbox"

if (Test-Path $workDir) {
    Remove-Item $workDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $workDir | Out-Null

Write-Host "=== 1. Payload Extraction Test (--extract) ==="
$pExt = Start-Process -FilePath $installerExe -ArgumentList "--extract `"$workDir`"" -Wait -PassThru -NoNewWindow
if ($pExt.ExitCode -ne 0) { throw "Extraction failed: $($pExt.ExitCode)" }
$expectedFiles = @(
    "resource_monitor.jss",
    "resource_monitor.jsh",
    "resource_monitor.jsm",
    "resource_monitor.jsd",
    "resource_monitor_helper.exe",
    "resource_monitor_sensors.exe",
    "lhm\LibreHardwareMonitorLib.dll",
    "connect.wav",
    "disconnect.wav",
    "README.md"
)
foreach ($f in $expectedFiles) {
    $p = Join-Path $workDir $f
    if (!(Test-Path $p)) { throw "Missing extracted payload: $f" }
}
Write-Host "PASS: All $($expectedFiles.Count) payloads (incl. lhm_libs) extracted cleanly."

$helperExe = Join-Path $workDir "resource_monitor_helper.exe"
$iniPath = Join-Path $workDir "resource_monitor.ini"
$uiIniPath = Join-Path $workDir "resource_monitor_ui.ini"

Write-Host "`n=== 2. Multi-Language Parity & Placeholder Check (All 36 Locales) ==="
$allLocales = @(
    "en", "tr", "an", "ar", "bg", "da", "de", "de_CH", "es", "es_CO",
    "fa", "fi", "fr", "gl", "he", "hr", "hu", "it", "ja", "kmr",
    "ko", "ne", "nl", "pl", "pt_BR", "pt_PT", "ro", "ru", "sk", "sl",
    "sr", "ta", "uk", "vi", "zh_CN", "zh_TW"
)
$cmds = @("summary", "cpu", "ram", "drives", "wifi", "os", "uptime", "gpu", "gpumem")

$swLang = [System.Diagnostics.Stopwatch]::StartNew()
# Start daemon once so all 36x9 = 324 checks run via pipe at high speed!
$daemonProc = Start-Process -FilePath $helperExe -ArgumentList "--daemon --ini `"$iniPath`" --ui-ini `"$uiIniPath`" --jaws-lang enu" -PassThru -WindowStyle Hidden
Start-Sleep -Milliseconds 600

try {
    Add-Type -TypeDefinition @"
using System.Runtime.InteropServices;
public class IniW {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    public static extern bool WritePrivateProfileString(string s, string k, string v, string f);
}
"@ -ErrorAction SilentlyContinue
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8

    function Invoke-HelperOut([string]$cmdName) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $helperExe
        $psi.Arguments = "--cmd $cmdName --ini `"$iniPath`" --ui-ini `"$uiIniPath`" --stdout"
        $psi.UseShellExecute = $false
        $psi.RedirectStandardOutput = $true
        $psi.RedirectStandardError = $true
        $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $psi.CreateNoWindow = $true
        $p = [System.Diagnostics.Process]::Start($psi)
        $txt = $p.StandardOutput.ReadToEnd()
        $p.WaitForExit()
        if ($p.ExitCode -ne 0) { return "" }
        return $txt.Trim()
    }

    $totalChecks = 0
    $placeholderBugs = 0
    foreach ($lang in $allLocales) {
        [IniW]::WritePrivateProfileString("Settings", "Language", $lang, $iniPath) | Out-Null

        foreach ($cmd in $cmds) {
            $out = Invoke-HelperOut $cmd
            if ([string]::IsNullOrWhiteSpace($out)) {
                throw "Empty/failed output for lang=$lang cmd=$cmd"
            }
            if ($out -match '\{[A-Za-z0-9_]*\}') {
                Write-Warning "Unreplaced placeholder in lang=$lang cmd=$cmd -> $out"
                $placeholderBugs++
            }
            $totalChecks++
        }
    }
    $swLang.Stop()
    if ($placeholderBugs -gt 0) {
        throw "Found $placeholderBugs unreplaced placeholder(s)!"
    }
    Write-Host "PASS: Verified $totalChecks localized command outputs across 36 languages in $([math]::Round($swLang.Elapsed.TotalSeconds, 2))s (0 placeholder errors)."

    # Reset back to tr for unit/pipe tests
    [IniW]::WritePrivateProfileString("Settings", "Language", "tr", $iniPath) | Out-Null

    Write-Host "`n=== 3. Size Unit, GPU Fallback & New Features Tests ==="
    foreach ($unit in @("traditional", "alternative", "verbose", "iec", "si")) {
        [IniW]::WritePrivateProfileString("Settings", "MemorySizeUnit", $unit, $iniPath) | Out-Null
        $ramOut = Invoke-HelperOut "ram"
        Write-Host "  MemorySizeUnit=$unit -> $ramOut"
    }
    foreach ($tunit in @("celsius", "fahrenheit")) {
        [IniW]::WritePrivateProfileString("Settings", "GpuTempUnit", $tunit, $iniPath) | Out-Null
        $gpuOut = Invoke-HelperOut "gpu"
        Write-Host "  GpuTempUnit=$tunit -> $gpuOut"
    }
    [IniW]::WritePrivateProfileString("Settings", "MemorySizeUnit", "alternative", $iniPath) | Out-Null
    [IniW]::WritePrivateProfileString("Settings", "GpuTempUnit", "celsius", $iniPath) | Out-Null

    Write-Host "  network    -> $(Invoke-HelperOut 'network')"
    Write-Host "  power      -> $(Invoke-HelperOut 'power')"
    Write-Host "  topprocs   -> $(Invoke-HelperOut 'topprocs')"
    Write-Host "  temps      -> $(Invoke-HelperOut 'temps')"
    Write-Host "  fans       -> $(Invoke-HelperOut 'fans')"
    Write-Host "  test-wgpu  -> $(Invoke-HelperOut 'test-wgpu')"

    # Test visibility filter & markdown copy format
    [IniW]::WritePrivateProfileString("Settings", "Show_Wifi", "0", $iniPath) | Out-Null
    [IniW]::WritePrivateProfileString("Settings", "CopyFormat", "markdown", $iniPath) | Out-Null
    $visResIni = Join-Path $workDir "vis_res.ini"
    $psiVis = New-Object System.Diagnostics.ProcessStartInfo
    $psiVis.FileName = $helperExe
    $psiVis.Arguments = "--cmd all --ini `"$iniPath`" --out `"$visResIni`" --ui-ini `"$uiIniPath`""
    $psiVis.UseShellExecute = $false; $psiVis.CreateNoWindow = $true
    $pVis = [System.Diagnostics.Process]::Start($psiVis); $pVis.WaitForExit()
    $visText = Get-Content $visResIni -Raw
    if ($visText -notmatch "Count=13" -or $visText -notmatch "CopyFormat=markdown") {
        throw "Visibility filter / CopyFormat test failed!"
    }
    Write-Host "  PASS: Visibility filter (Count=13 when Show_Wifi=0) and CopyFormat=markdown verified."
    [IniW]::WritePrivateProfileString("Settings", "Show_Wifi", "1", $iniPath) | Out-Null
    [IniW]::WritePrivateProfileString("Settings", "CopyFormat", "plain", $iniPath) | Out-Null

    Write-Host "`n=== 4. Named Pipe Concurrency & Threading Stress Test ==="
    $csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $stressCs = Join-Path $root "tests\PipeStressTest.cs"
    $stressExe = Join-Path $workDir "PipeStressTest.exe"
    & $csc /nologo /optimize+ /out:"$stressExe" "$stressCs"
    if ($LASTEXITCODE -ne 0) { throw "PipeStressTest compile failed" }

    & $stressExe "$iniPath" "$uiIniPath"
    if ($LASTEXITCODE -ne 0) { throw "PipeStressTest failed with exit code $LASTEXITCODE" }

    Write-Host "`n=== 5. End-to-End EXE Invocation Latency Benchmark ==="
    $resIni = Join-Path $workDir "res.ini"
    foreach ($cmd in @("all", "summary", "cpu", "ram", "drives", "wifi", "network", "power", "topprocs", "temps", "fans", "os", "uptime", "gpu", "gpumem")) {
        $times = @()
        for ($i = 0; $i -lt 5; $i++) {
            $psiBench = New-Object System.Diagnostics.ProcessStartInfo
            $psiBench.FileName = $helperExe
            $psiBench.Arguments = "--cmd $cmd --ini `"$iniPath`" --out `"$resIni`" --ui-ini `"$uiIniPath`""
            $psiBench.UseShellExecute = $false
            $psiBench.CreateNoWindow = $true
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            $pBench = [System.Diagnostics.Process]::Start($psiBench)
            $pBench.WaitForExit()
            $sw.Stop()
            if ($pBench.ExitCode -ne 0) { throw "Bench cmd=$cmd failed" }
            $times += $sw.Elapsed.TotalMilliseconds
        }
        $avg = [math]::Round(($times | Measure-Object -Average).Average, 1)
        $min = [math]::Round(($times | Measure-Object -Minimum).Minimum, 1)
        $max = [math]::Round(($times | Measure-Object -Maximum).Maximum, 1)
        Write-Host ("  CLI --cmd {0,-8}: avg={1,5} ms  min={2,5} ms  max={3,5} ms" -f $cmd, $avg, $min, $max)
    }

    Write-Host "`n=== 6. Daemon Resource Footprint Check ==="
    $daemonProc.Refresh()
    $memMb = [math]::Round($daemonProc.WorkingSet64 / 1MB, 2)
    $threads = $daemonProc.Threads.Count
    $handles = $daemonProc.HandleCount
    Write-Host "  Daemon PID=$($daemonProc.Id): WorkingSet=${memMb} MB, Threads=$threads, Handles=$handles"
}
finally {
    Write-Host "`n=== 7. Clean Daemon Shutdown Test ==="
    & $helperExe --cmd stop --ini $iniPath | Out-Null
    if (-not $daemonProc.WaitForExit(3000)) {
        $daemonProc.Kill()
        throw "Daemon did not stop cleanly on --cmd stop"
    }
    $sensExe = Join-Path $workDir "resource_monitor_sensors.exe"
    if (Test-Path $sensExe) {
        $psStop = Start-Process -FilePath $sensExe -ArgumentList "--stop" -Wait -PassThru
    }
    Write-Host "PASS: Daemon exited cleanly (ExitCode=$($daemonProc.ExitCode))."
}

Write-Host "`n=== 8. JAWS Script & Patched DEFAULT.JSS Compile Verification ==="
$jawsUser = Join-Path $env:TEMP "rm_compile_verify"
$scompile = "C:\Program Files\Freedom Scientific\JAWS\2027\scompile.exe"
$sharedRoot = "C:\ProgramData\Freedom Scientific\JAWS\2027\Scripts"
New-Item -ItemType Directory -Force -Path $jawsUser | Out-Null
try {
    Copy-Item (Join-Path $sharedRoot "HJConst.JSH"), (Join-Path $sharedRoot "Default.jsb") $jawsUser -Force
    Copy-Item (Join-Path $sharedRoot "enu\builtin.jsd"), (Join-Path $sharedRoot "enu\default.jsd") $jawsUser -Force
    foreach ($f in @("resource_monitor.jss", "resource_monitor.jsh", "resource_monitor.jsm", "resource_monitor.jsd")) {
        Copy-Item (Join-Path $srcDir $f) (Join-Path $jawsUser $f) -Force
    }
    $testDef = Join-Path $jawsUser "RM_TEST_DEFAULT.JSS"

    @"
use "default.jsb"
use "resource_monitor.jsb"
import "resource_monitor.jsd"

Script RMOpenDashboard ()
    RMHandleOpenDashboard ()
EndScript
Script RMAnnounceSummary ()
    RMHandleSummary ()
EndScript
Script RMAnnounceProcessor ()
    RMHandleProcessor ()
EndScript
Script RMAnnounceMemory ()
    RMHandleMemory ()
EndScript
Script RMAnnounceDrives ()
    RMHandleDrives ()
EndScript
Script RMAnnounceWifi ()
    RMHandleWifi ()
EndScript
Script RMAnnounceNetwork ()
    RMHandleNetwork ()
EndScript
Script RMAnnouncePower ()
    RMHandlePower ()
EndScript
Script RMAnnounceTopProcesses ()
    RMHandleTopProcesses ()
EndScript
Script RMAnnounceTemps ()
    RMHandleHardwareTemps ()
EndScript
Script RMAnnounceFans ()
    RMHandleFanSpeeds ()
EndScript
Script RMAnnounceOsVersion ()
    RMHandleOsVersion ()
EndScript
Script RMAnnounceUptime ()
    RMHandleUptime ()
EndScript
Script RMAnnounceGpu ()
    RMHandleGpu ()
EndScript
Script RMAnnounceGpuMemory ()
    RMHandleGpuMemory ()
EndScript
Script RMExitLayer ()
    RMHandleExitLayer ()
EndScript
Script RMLayerHelp ()
    RMHandleLayerHelp ()
EndScript
Script RMOpenSettings ()
    RMHandleOpenSettings ()
EndScript
"@ | Set-Content -Path $testDef -Encoding ASCII

    Push-Location $jawsUser
    try {
        & $scompile --dir=. "resource_monitor.jss"
        if ($LASTEXITCODE -ne 0) { throw "resource_monitor.jss compile failed" }
        & $scompile --dir=. "RM_TEST_DEFAULT.JSS"
        if ($LASTEXITCODE -ne 0) { throw "RM_TEST_DEFAULT.JSS compile failed" }
        Write-Host "PASS: Both resource_monitor.jss and bridged DEFAULT.JSS compiled with exit code 0."
    }
    finally {
        Pop-Location
    }
}
finally {
    if (Test-Path $jawsUser) { Remove-Item $jawsUser -Recurse -Force -ErrorAction SilentlyContinue }
}

if (Test-Path $workDir) {
    Remove-Item $workDir -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "`nALL TESTS PASSED!"
