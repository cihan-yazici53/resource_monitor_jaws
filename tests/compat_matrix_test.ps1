$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$exe = Join-Path $root "ResourceMonitor_JAWS_Kurulum.exe"
$scompile = "C:\Program Files\Freedom Scientific\JAWS\2027\scompile.exe"
$jawsRoot = "C:\Users\$env:USERNAME\AppData\Roaming\Freedom Scientific\JAWS\2027\Settings"

Write-Host "=== 1. Self-Test CLI Verification (--self-test) ==="
$reportPath = Join-Path $root "tests\self_test_report.txt"
$pSelf = Start-Process -FilePath $exe -ArgumentList "--self-test `"$reportPath`"" -Wait -PassThru -NoNewWindow
Get-Content $reportPath
Remove-Item $reportPath -Force -ErrorAction SilentlyContinue
if ($pSelf.ExitCode -ne 0) { throw "Self-test failed: $($pSelf.ExitCode)" }

Write-Host "`n=== 2. Simulated Other-PC JAWS Profile Matrix ==="
# Load InstallerCore directly from ResourceMonitorInstaller.cs? Easier: compile a tiny test driver referencing InstallerCore
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$instCs = Join-Path $root "installer\ResourceMonitorInstaller.cs"
$srcDir = Join-Path $root "src"
$driverExe = Join-Path $root "tests\CompatDriver.exe"
$driverCs = Join-Path $root "tests\CompatDriver.cs"

@"
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ResourceMonitorInstaller
{
    internal static class CompatRunner
    {
        public static int Run(string userDir, string scompile, string lang)
        {
            JawsTarget target = new JawsTarget
            {
                Version = "2027",
                Language = lang,
                ProgramDir = Path.GetDirectoryName(scompile),
                SCompilePath = scompile,
                UserSettingsDir = userDir
            };
            List<ShortcutEntry> shortcuts = KeyHelper.CreateDefaultShortcuts();
            string msg;
            bool ok1 = InstallerCore.InstallTarget(target, "auto", shortcuts, true, true, out msg);
            Console.WriteLine("  Install: " + ok1 + " | " + msg);
            if (!ok1) return 1;

            // Verify no orphaned :SearchRank at top of DEFAULT.JSD
            string jsd = File.ReadAllText(Path.Combine(userDir, "DEFAULT.JSD"));
            if (!jsd.TrimStart().StartsWith(":script ", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("  ERROR: DEFAULT.JSD does not start with :script!");
                return 2;
            }

            bool ok2 = InstallerCore.UninstallTarget(target, out msg);
            Console.WriteLine("  Uninstall: " + ok2 + " | " + msg);
            if (!ok2) return 3;

            string jsdAfter = File.Exists(Path.Combine(userDir, "DEFAULT.JSD"))
                ? File.ReadAllText(Path.Combine(userDir, "DEFAULT.JSD"))
                : "";
            if (!string.IsNullOrWhiteSpace(jsdAfter) && !jsdAfter.TrimStart().StartsWith(":script ", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("  ERROR: Post-uninstall DEFAULT.JSD has orphaned header!");
                return 4;
            }
            return 0;
        }
    }
}
"@ | Set-Content -Path $driverCs -Encoding UTF8

# Build test exe using Program entry override? Simpler: replace Main in a temp copy of Installer.cs
$instCode = Get-Content $instCs -Raw
$patchedCode = $instCode -replace 'private static int Main\(string\[\] args\)', 'private static int UnusedMain(string[] args)'
$patchedCode += @"

namespace ResourceMonitorInstaller
{
    internal static class TestEntry
    {
        [STAThread]
        private static int Main(string[] args)
        {
            return CompatRunner.Run(args[0], args[1], args[2]);
        }
    }
}
"@
$tmpInstCs = Join-Path $root "tests\TempInst.cs"
Set-Content -Path $tmpInstCs -Value $patchedCode -Encoding UTF8

$resArgs = @(
    "/nologo", "/platform:anycpu", "/optimize+", "/codepage:65001",
    "/r:System.IO.Compression.dll", "/r:System.IO.Compression.FileSystem.dll",
    "/out:`"$driverExe`"",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor.jss')`",resource_monitor.jss",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor.jsh')`",resource_monitor.jsh",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor.jsm')`",resource_monitor.jsm",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor.jsd')`",resource_monitor.jsd",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor_helper.exe')`",resource_monitor_helper.exe",
    "/resource:`"$(Join-Path $srcDir 'resource_monitor_sensors.exe')`",resource_monitor_sensors.exe",
    "/resource:`"$(Join-Path $srcDir 'lhm_libs.zip')`",lhm_libs.zip",
    "/resource:`"$(Join-Path $srcDir 'connect.wav')`",connect.wav",
    "/resource:`"$(Join-Path $srcDir 'disconnect.wav')`",disconnect.wav",
    "/resource:`"$(Join-Path $root 'README.md')`",README.md",
    "`"$tmpInstCs`"", "`"$driverCs`""
)
& $csc @resArgs
if ($LASTEXITCODE -ne 0) { throw "CompatDriver compile failed" }

$testLang = "zztest"
$testDir = Join-Path $jawsRoot $testLang

try {
    $scenarios = @(
        "EmptyNewUserProfile",
        "NoUseLinesInDefaultJss",
        "Utf8BomWithTurkishAndAutoStart",
        "CorruptedOrphanJsdHeader",
        "ReadOnlyDefaultFiles",
        "LegacyTurkishPackUncompilableDefaultJss"
    )
    foreach ($sc in $scenarios) {
        Write-Host "Scenario: $sc"
        if (Test-Path $testDir) { Remove-Item $testDir -Recurse -Force }
        New-Item -ItemType Directory -Force -Path $testDir | Out-Null

        if ($sc -eq "LegacyTurkishPackUncompilableDefaultJss") {
            Copy-Item "C:\ProgramData\Freedom Scientific\JAWS\2027\Scripts\Default.jsb" (Join-Path $testDir "DEFAULT.jsb") -Force
            Set-Content (Join-Path $testDir "DEFAULT.JSS") "Script TurkishOld ()`r`n    SayString (cwn_ResearchIt_Input_dlg)`r`nEndScript`r`n" -Encoding Default
        }
        elseif ($sc -eq "NoUseLinesInDefaultJss") {
            Set-Content (Join-Path $testDir "DEFAULT.JSS") "Script MyCustom ()`r`n    SayString (`"hi`")`r`nEndScript`r`n" -Encoding Default
        }
        elseif ($sc -eq "Utf8BomWithTurkishAndAutoStart") {
            $utf8Bom = New-Object System.Text.UTF8Encoding($true)
            [System.IO.File]::WriteAllText((Join-Path $testDir "DEFAULT.JSS"), "use `"default.jsb`"`r`nvoid function AutoStartEvent ()`r`nAutoStartEvent ()`r`nEndFunction`r`nScript Deneme ()`r`n    SayString (`"Merhaba Dünya`")`r`nEndScript`r`n", $utf8Bom)
        }
        elseif ($sc -eq "CorruptedOrphanJsdHeader") {
            Set-Content (Join-Path $testDir "DEFAULT.JSD") ":SearchRank 1`r`n:Synopsis Orphaned line`r`n:Category Broken`r`n`r`n:script ExistingScript`r`n:Synopsis Valid`r`n" -Encoding Default
        }
        elseif ($sc -eq "ReadOnlyDefaultFiles") {
            Set-Content (Join-Path $testDir "DEFAULT.JSS") "use `"default.jsb`"`r`n" -Encoding Default
            Set-Content (Join-Path $testDir "DEFAULT.JKM") "[Common Keys]`r`n" -Encoding Default
            Set-Content (Join-Path $testDir "DEFAULT.JSD") ":script ExistingScript`r`n:Synopsis Valid`r`n" -Encoding Default
            foreach ($fn in @("DEFAULT.JSS", "DEFAULT.JKM", "DEFAULT.JSD")) {
                (Get-Item (Join-Path $testDir $fn)).IsReadOnly = $true
            }
        }

        & $driverExe $testDir $scompile $testLang
        if ($LASTEXITCODE -ne 0) { throw "Scenario $sc failed with exit code $LASTEXITCODE" }
    }
    Write-Host "`nALL 5 OTHER-PC PROFILE SCENARIOS PASSED!"
}
finally {
    if (Test-Path $testDir) { Remove-Item $testDir -Recurse -Force -ErrorAction SilentlyContinue }
    Remove-Item $driverExe, $driverCs, $tmpInstCs -Force -ErrorAction SilentlyContinue
}
