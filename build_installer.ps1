$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (!(Test-Path $csc)) {
    throw "csc.exe bulunamadi: $csc"
}

Write-Output "1/3 Locale dosyalari uretiliyor..."
$genScript = Join-Path $root "tools\generate_locales.py"
& python "$genScript"
if ($LASTEXITCODE -ne 0) {
    throw "generate_locales.py basarisiz (ExitCode=$LASTEXITCODE)"
}

Write-Output "2/4 resource_monitor_helper.exe ve resource_monitor_sensors.exe derleniyor..."
$helperCs = Join-Path $srcDir "resource_monitor_helper.cs"
$localeCs = Join-Path $srcDir "LocaleData.generated.cs"
$helperExe = Join-Path $srcDir "resource_monitor_helper.exe"
& $csc /nologo /platform:anycpu /target:winexe /optimize+ /codepage:65001 /r:System.Management.dll /out:"$helperExe" "$helperCs" "$localeCs"
if ($LASTEXITCODE -ne 0) {
    throw "resource_monitor_helper.exe derlemesi basarisiz (ExitCode=$LASTEXITCODE)"
}

$lhmDir = Join-Path $root "lib\lhm"
$lhmRef = Join-Path $lhmDir "LibreHardwareMonitorLib.dll"
if (!(Test-Path $lhmRef)) {
    throw "LibreHardwareMonitorLib.dll bulunamadi: $lhmRef"
}
$sensorsCs = Join-Path $srcDir "resource_monitor_sensors.cs"
$sensorsExe = Join-Path $srcDir "resource_monitor_sensors.exe"
& $csc /nologo /platform:x64 /target:winexe /optimize+ /codepage:65001 "/r:$lhmRef" /out:"$sensorsExe" "$sensorsCs"
if ($LASTEXITCODE -ne 0) {
    throw "resource_monitor_sensors.exe derlemesi basarisiz (ExitCode=$LASTEXITCODE)"
}

$lhmZip = Join-Path $srcDir "lhm_libs.zip"
if (Test-Path $lhmZip) { Remove-Item $lhmZip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($lhmDir, $lhmZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Output "3/4 ResourceMonitor_JAWS_Kurulum.exe derleniyor..."
$installerCs = Join-Path $root "installer\ResourceMonitorInstaller.cs"
$outExe = Join-Path $root "ResourceMonitor_JAWS_Kurulum.exe"

$payloadMap = @{
    (Join-Path $srcDir "resource_monitor.jss")         = "resource_monitor.jss"
    (Join-Path $srcDir "resource_monitor.jsh")         = "resource_monitor.jsh"
    (Join-Path $srcDir "resource_monitor.jsm")         = "resource_monitor.jsm"
    (Join-Path $srcDir "resource_monitor.jsd")         = "resource_monitor.jsd"
    (Join-Path $srcDir "resource_monitor_helper.exe")  = "resource_monitor_helper.exe"
    (Join-Path $srcDir "resource_monitor_sensors.exe") = "resource_monitor_sensors.exe"
    $lhmZip                                            = "lhm_libs.zip"
    (Join-Path $srcDir "connect.wav")                  = "connect.wav"
    (Join-Path $srcDir "disconnect.wav")               = "disconnect.wav"
    (Join-Path $root   "README.md")                    = "README.md"
}

$resArgs = @()
foreach ($kv in $payloadMap.GetEnumerator()) {
    if (!(Test-Path $kv.Key)) {
        throw "Eksik kurulum dosyasi: $($kv.Key)"
    }
    $resArgs += "/resource:`"$($kv.Key)`",$($kv.Value)"
}

$cscArgs = @(
    "/nologo",
    "/platform:anycpu",
    "/target:winexe",
    "/optimize+",
    "/codepage:65001",
    "/r:System.IO.Compression.dll",
    "/r:System.IO.Compression.FileSystem.dll",
    "/out:`"$outExe`""
) + $resArgs + @("`"$installerCs`"")

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) {
    throw "Installer derlemesi basarisiz (ExitCode=$LASTEXITCODE)"
}

Write-Output "Basariyla olusturuldu: $outExe ($((Get-Item $outExe).Length) bayt)"
