using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Mop.Core.Repair;

namespace Mop.Platform.Windows;

/// <summary>
/// Windows onarım görevleri (Tron, winutil) ve bozuk ayar kontrolleri (RepairBadTweaks).
/// Komutlar sadece Windows'un kendi araçlarıdır: DISM, sfc, chkdsk, netsh, sc, reg, powercfg…
/// </summary>
public sealed partial class WindowsRepairPlatform : IRepairPlatform
{
    private const string Current = @"SYSTEM\CurrentControlSet";
    private const string Control001 = @"SYSTEM\ControlSet001";
    private const string PowerShell = "powershell.exe";

    public WindowsRepairPlatform()
    {
        Tasks = BuildTasks();
        TweakChecks = BuildTweakChecks();
    }

    public IReadOnlyList<RepairTask> Tasks { get; }

    public IReadOnlyList<TweakCheck> TweakChecks { get; }

    public RepairTask RestorePoint { get; } = new("restore_point", RepairCategory.Security,
    [
        Ps("Checkpoint-Computer -Description 'MOP' -RestorePointType MODIFY_SETTINGS"),
    ]);

    private IReadOnlyList<RepairTask> BuildTasks()
    {
        var tasks = BuildBaseTasks();
        IReadOnlyList<RepairStep> StepsOf(string id) => tasks.Single(t => t.Id == id).Steps;
        // Belirtiye göre sihirbazlar: aynı adımlar, kullanıcının anladığı adla bir arada.
        return
        [
            new("fix_no_internet", RepairCategory.Troubleshoot, StepsOf("network_reset"), NeedsRestart: true),
            new("fix_no_sound", RepairCategory.Troubleshoot,
            [
                .. StopServices("Audiosrv", "AudioEndpointBuilder"),
                .. StartServices("AudioEndpointBuilder", "Audiosrv"),
            ]),
            new("fix_printer", RepairCategory.Troubleshoot, StepsOf("print_spooler")),
            new("fix_windows_update", RepairCategory.Troubleshoot, StepsOf("windows_update_reset"), NeedsRestart: true),
            new("fix_store", RepairCategory.Troubleshoot,
            [
                .. StepsOf("store_reset"),
                Ps("Get-AppxPackage -AllUsers Microsoft.WindowsStore | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register (Join-Path $_.InstallLocation 'AppXManifest.xml') }") with { ContinueOnError = true },
            ]),
            new("fix_icons", RepairCategory.Troubleshoot, StepsOf("icon_cache"), RequiresAdmin: false, Disruptive: true),
            new("fix_programs_wont_open", RepairCategory.Troubleshoot, StepsOf("file_associations")),
            .. tasks,
        ];
    }

    /// <summary>.exe, .lnk, .bat gibi dosyaların açılma ayarını Windows varsayılanına döndürür (TRON'un dosya ilişkilendirme onarımı).</summary>
    private static IEnumerable<RepairStep> FileAssociationSteps()
    {
        (string Ext, string ProgId)[] types = [(".exe", "exefile"), (".lnk", "lnkfile"), (".bat", "batfile"), (".cmd", "cmdfile"), (".com", "comfile"), (".reg", "regfile"), (".msi", "Msi.Package")];
        foreach (var (ext, progId) in types)
        {
            yield return new RepairStep("reg.exe", ["delete", $@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\UserChoice", "/f"], ContinueOnError: true);
            yield return new RepairStep("reg.exe", ["delete", $@"HKCU\Software\Classes\{ext}", "/f"], ContinueOnError: true);
            yield return Step("reg.exe", "add", $@"HKLM\SOFTWARE\Classes\{ext}", "/ve", "/d", progId, "/f");
        }
        foreach (var progId in new[] { "exefile", "batfile", "cmdfile", "comfile" })
            yield return Step("reg.exe", "add", $@"HKLM\SOFTWARE\Classes\{progId}\shell\open\command", "/ve", "/d", "\"%1\" %*", "/f");
    }

    private IReadOnlyList<RepairTask> BuildBaseTasks() =>
    [
        RestorePoint,
        new("system_files", RepairCategory.System,
        [
            Step("DISM.exe", "/Online", "/Cleanup-Image", "/RestoreHealth"),
            new RepairStep("sfc.exe", ["/scannow"], Encoding: OutputEncoding.Utf16),
        ]),
        new("disk_check", RepairCategory.System,
        [
            // chkdsk 1 (hata düzeltildi) ve 2 (temizlik yapıldı) da döndürebilir; çıktı belirleyicidir.
            Step("chkdsk.exe", "%SystemDrive%", "/scan") with { ContinueOnError = true },
        ]),
        new("component_cleanup", RepairCategory.System,
        [
            Step("DISM.exe", "/Online", "/Cleanup-Image", "/StartComponentCleanup"),
        ]),
        new("wmi_repair", RepairCategory.System,
        [
            Step(@"%WinDir%\System32\wbem\winmgmt.exe", "/verifyrepository") with { ContinueOnError = true },
            Step(@"%WinDir%\System32\wbem\winmgmt.exe", "/salvagerepository"),
        ]),
        new("file_associations", RepairCategory.System, [.. FileAssociationSteps()]),
        new("power_defaults", RepairCategory.System,
        [
            Step("powercfg.exe", "-restoredefaultschemes"),
        ]),
        // Güç planı seçimi yönetici yetkisi istemez.
        new("power_balanced", RepairCategory.System,
        [
            Step("powercfg.exe", "-setactive", "381b4222-f694-41f0-9685-ff5bb260df2e"),
        ], RequiresAdmin: false),
        new("power_high", RepairCategory.System,
        [
            Step("powercfg.exe", "-duplicatescheme", "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c") with { ContinueOnError = true },
            Step("powercfg.exe", "-setactive", "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"),
        ], RequiresAdmin: false),
        // Nihai Performans gizli bir şablondur; aynı kimlikle kopyalanıp etkinleştirilir.
        new("power_ultimate", RepairCategory.System,
        [
            Step("powercfg.exe", "-duplicatescheme", "e9a42b02-d5df-448d-aa00-03f14749eb61", "e9a42b02-d5df-448d-aa00-03f14749eb61") with { ContinueOnError = true },
            Step("powercfg.exe", "-setactive", "e9a42b02-d5df-448d-aa00-03f14749eb61"),
        ]),
        new("pagefile_auto", RepairCategory.System,
        [
            Ps("Get-CimInstance Win32_ComputerSystem | Set-CimInstance -Property @{AutomaticManagedPagefile=$true}"),
        ], NeedsRestart: true),
        new("time_sync", RepairCategory.System,
        [
            Step("net.exe", "start", "w32time") with { ContinueOnError = true },
            Step("w32tm.exe", "/resync", "/force"),
        ]),
        new("network_reset", RepairCategory.Network,
        [
            Step("netsh.exe", "winsock", "reset"),
            // "int ip reset" bazı anahtarlarda "erişim reddedildi" yazsa da sıfırlamayı yapar.
            Step("netsh.exe", "int", "ip", "reset") with { ContinueOnError = true },
            Step("netsh.exe", "winhttp", "reset", "proxy") with { ContinueOnError = true },
            Step("ipconfig.exe", "/flushdns"),
        ], NeedsRestart: true),
        new("dns_flush", RepairCategory.Network,
        [
            // Güncel Windows sürümlerinde /flushdns de yönetici ister.
            Step("ipconfig.exe", "/flushdns"),
        ]),
        new("windows_update_reset", RepairCategory.Updates,
        [
            .. StopServices("wuauserv", "bits", "cryptsvc", "msiserver"),
            Cmd("rd", "/s", "/q", @"%WinDir%\SoftwareDistribution.old"),
            Cmd("ren", @"%WinDir%\SoftwareDistribution", "SoftwareDistribution.old"),
            Cmd("rd", "/s", "/q", @"%WinDir%\System32\catroot2.old"),
            Cmd("ren", @"%WinDir%\System32\catroot2", "catroot2.old"),
            .. StartServices("cryptsvc", "bits", "wuauserv"),
        ], NeedsRestart: true),
        new("store_reset", RepairCategory.Apps,
        [
            Step("wsreset.exe") with { ContinueOnError = true },
        ], RequiresAdmin: false),
        new("winget_repair", RepairCategory.Apps,
        [
            Ps("Add-AppxPackage -RegisterByFamilyName -MainPackage Microsoft.DesktopAppInstaller_8wekyb3d8bbwe"),
        ], RequiresAdmin: false),
        new("icon_cache", RepairCategory.Caches,
        [
            Step("taskkill.exe", "/f", "/im", "explorer.exe") with { ContinueOnError = true },
            Cmd("del", "/a", "/q", @"%LocalAppData%\IconCache.db"),
            Cmd("del", "/a", "/q", @"%LocalAppData%\Microsoft\Windows\Explorer\iconcache_*.db"),
            Step("explorer.exe") with { ContinueOnError = true },
        ], RequiresAdmin: false, Disruptive: true),
        new("font_cache", RepairCategory.Caches,
        [
            .. StopServices("FontCache"),
            Cmd("del", "/f", "/s", "/q", @"%WinDir%\ServiceProfiles\LocalService\AppData\Local\FontCache\*"),
            Cmd("del", "/f", "/q", @"%WinDir%\System32\FNTCACHE.DAT"),
            .. StartServices("FontCache"),
        ], NeedsRestart: true),
        new("print_spooler", RepairCategory.Caches,
        [
            .. StopServices("spooler"),
            Cmd("del", "/f", "/s", "/q", @"%WinDir%\System32\spool\PRINTERS\*"),
            .. StartServices("spooler"),
        ]),
        new("windows_disk_cleanup", RepairCategory.Space,
        [
            // Windows Disk Temizleme'nin yönetici kategorileri; sıfırlama için gereken ESD dosyalarına dokunulmaz.
            Ps("$k='HKLM:\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\VolumeCaches'; " +
               "foreach($n in @(" + string.Join(",", DiskCleanupHandlers.Select(h => $"'{h}'")) + ")) { " +
               "if (Test-Path \"$k\\$n\") { Set-ItemProperty -Path \"$k\\$n\" -Name StateFlags4242 -Value 2 -Type DWord } }"),
            Step("cleanmgr.exe", "/sagerun:4242"),
        ]),
        // Silinmiş dosyaların izlerini boş alandan siler (3 geçiş). SSD'de anlamı azdır ve uzun sürer.
        new("wipe_free_space", RepairCategory.Security,
        [
            Step("cipher.exe", "/w:%SystemDrive%\\"),
        ], Disruptive: true),
        new("hibernate_off", RepairCategory.Space,
        [
            Step("powercfg.exe", "/hibernate", "off"),
        ]),
        new("reserved_storage_off", RepairCategory.Space,
        [
            Step("DISM.exe", "/Online", "/Set-ReservedStorageState", "/State:Disabled"),
        ]),
        new("compact_os", RepairCategory.Space,
        [
            Step("compact.exe", "/compactos:always"),
        ]),
        new("dotnet_ngen", RepairCategory.System,
        [
            Step(@"%WinDir%\Microsoft.NET\Framework64\v4.0.30319\ngen.exe", "executeQueuedItems") with { ContinueOnError = true },
            Step(@"%WinDir%\Microsoft.NET\Framework\v4.0.30319\ngen.exe", "executeQueuedItems") with { ContinueOnError = true },
        ]),
        new("defender_scan", RepairCategory.Security,
        [
            Step(@"%ProgramFiles%\Windows Defender\MpCmdRun.exe", "-SignatureUpdate") with { ContinueOnError = true },
            Step(@"%ProgramFiles%\Windows Defender\MpCmdRun.exe", "-Scan", "-ScanType", "1"),
        ]),
        .. Features.WindowsFeatures.Tasks(),
    ];

    private IReadOnlyList<TweakCheck> BuildTweakChecks() =>
    [
        new("svchost_split", DetectSvcHostSplit,
            [.. RegAddBoth(@"Control", "SvcHostSplitThresholdInKB", 3670016)]),

        new("bcdedit", DetectBcdedit,
        [
            .. new[] { "useplatformclock", "disabledynamictick", "useplatformtick", "tscsyncpolicy" }
                .Select(v => Step("bcdedit.exe", "/deletevalue", v) with { ContinueOnError = true }),
        ]),

        new("win32_priority", () => ChangedUnless(@"Control\PriorityControl", "Win32PrioritySeparation", 38),
            [.. RegAddBoth(@"Control\PriorityControl", "Win32PrioritySeparation", 38)]),

        new("tcp_autotuning", DetectAutoTuning,
            [Step("netsh.exe", "interface", "tcp", "set", "global", "autotuninglevel=normal")], NeedsRestart: false),

        new("prefetch", () => ChangedUnless(@"Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher", 3),
            [.. RegAddBoth(@"Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher", 3)]),

        new("sysmain", () => Dword(Registry.LocalMachine, $@"{Current}\Services\SysMain", "Start") is null or 2 ? TweakState.Default : TweakState.Changed,
        [
            Step("sc.exe", "config", "SysMain", "start=", "auto"),
            Step("sc.exe", "start", "SysMain") with { ContinueOnError = true },
        ]),

        new("ordinary_dpc", () => Both(@"Control\Session Manager\kernel", "ThreadDpcEnable") is (0, _) or (_, 0) ? TweakState.Changed : TweakState.Default,
            [.. RegDeleteBoth(@"Control\Session Manager\kernel", "ThreadDpcEnable")]),

        new("error_reporting", () =>
            Dword(Registry.LocalMachine, $@"{Current}\Services\WerSvc", "Start") is not (null or 3)
            || Dword(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled") == 1
                ? TweakState.Changed : TweakState.Default,
        [
            Step("sc.exe", "config", "WerSvc", "start=", "demand"),
            RegDelete(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting", "Disabled"),
        ], NeedsRestart: false),

        new("spectre_meltdown", () =>
            Both(@"Control\Session Manager\Memory Management", "FeatureSettingsOverride") is (3, _) or (_, 3)
            || Both(@"Control\Session Manager\Memory Management", "FeatureSettingsOverrideMask") is (3, _) or (_, 3)
                ? TweakState.Changed : TweakState.Default,
        [
            .. RegDeleteBoth(@"Control\Session Manager\Memory Management", "FeatureSettingsOverride"),
            .. RegDeleteBoth(@"Control\Session Manager\Memory Management", "FeatureSettingsOverrideMask"),
        ]),

        new("hpet", DetectHpet,
            [Ps(@"Get-PnpDevice -InstanceId 'ACPI\PNP0103\*' | Enable-PnpDevice -Confirm:$false")]),

        new("input_queue", () =>
            new[] { Both(@"Services\kbdclass\Parameters", "KeyboardDataQueueSize"), Both(@"Services\mouclass\Parameters", "MouseDataQueueSize") }
                .Any(v => v.Current is not (null or 100) || v.Control001 is not (null or 100))
                ? TweakState.Changed : TweakState.Default,
        [
            .. RegAddBoth(@"Services\kbdclass\Parameters", "KeyboardDataQueueSize", 100),
            .. RegAddBoth(@"Services\mouclass\Parameters", "MouseDataQueueSize", 100),
        ]),

        new("csrss_priority", () =>
            KeyExists(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\csrss.exe\PerfOptions")
                ? TweakState.Changed : TweakState.Default,
            [Step("reg.exe", "delete", @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\csrss.exe\PerfOptions", "/f")]),

        new("multiplane_overlay", () =>
            Dword(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode") is null ? TweakState.Default : TweakState.Changed,
            [RegDelete(@"HKLM\SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode")]),

        new("memory_management", DetectMemoryManagement,
        [
            .. MemoryZeroValues.Select(v => Step("reg.exe", "add", $@"HKLM\{Current}\Control\Session Manager\Memory Management", "/v", v, "/t", "REG_DWORD", "/d", "0", "/f")),
            .. MemoryExtraValues.Select(v => RegDelete($@"HKLM\{Current}\Control\Session Manager\Memory Management", v)),
        ]),

        new("raw_mouse_throttle", () =>
            Dword(Registry.CurrentUser, @"Control Panel\Mouse", "RawMouseThrottleEnabled") is null ? TweakState.Default : TweakState.Changed,
        [
            .. new[] { "RawMouseThrottleEnabled", "RawMouseThrottleForced", "RawMouseThrottleDuration", "RawMouseThrottleLeeway" }
                .Select(v => RegDelete(@"HKCU\Control Panel\Mouse", v)),
        ]),

        new("global_timer_requests", () =>
            Dword(Registry.LocalMachine, $@"{Current}\Control\Session Manager\kernel", "GlobalTimerResolutionRequests") is null
                ? TweakState.Default : TweakState.Changed,
            [RegDelete($@"HKLM\{Current}\Control\Session Manager\kernel", "GlobalTimerResolutionRequests")]),
    ];

    // Windows Disk Temizleme kategorileri (VolumeCaches anahtar adları).
    private static readonly string[] DiskCleanupHandlers =
    [
        "Previous Installations", "Update Cleanup", "Temporary Setup Files", "Windows Upgrade Log Files",
        "Upgrade Discarded Files", "Device Driver Packages", "Old ChkDsk Files", "Setup Log Files",
        "Windows Reset Log Files", "Delivery Optimization Files", "Downloaded Program Files",
    ];

    // Windows varsayılanında 0 olan Memory Management değerleri (RepairBadTweaks).
    private static readonly string[] MemoryZeroValues =
    [
        "ClearPageFileAtShutdown", "DisablePagingExecutive", "LargeSystemCache", "NonPagedPoolQuota",
        "NonPagedPoolSize", "PagedPoolQuota", "PagedPoolSize", "SecondLevelDataCache", "SystemPages",
    ];

    // Windows'ta varsayılan olarak hiç bulunmayan, tweak araçlarının eklediği değerler.
    private static readonly string[] MemoryExtraValues =
    [
        "IoPageLockLimit", "CacheUnmapBehindLengthInMB", "SimulateCommitSavings", "TrackLockedPages", "TrackPtes",
        "DynamicMemory", "EnforceWriteProtection", "MakeLowMemory", "SystemCacheLimit", "SessionSpaceLimit",
        "WriteWatch", "SnapUnloads", "MapAllocationFragment", "Mirroring", "DontVerifyRandomDrivers", "EnableLowVaAccess",
    ];

    private static TweakState DetectSvcHostSplit()
    {
        var values = Both(@"Control", "SvcHostSplitThresholdInKB");
        // İstemci varsayılanı 3670016, sunucuda 3774873; değer hiç yoksa dokunulmamıştır.
        return values is (null, null) or (3670016, 3670016) or (3774873, 3774873) ? TweakState.Default : TweakState.Changed;
    }

    private static TweakState DetectMemoryManagement()
    {
        const string path = $@"{Current}\Control\Session Manager\Memory Management";
        if (MemoryZeroValues.Take(7).Any(v => Dword(Registry.LocalMachine, path, v) is not (null or 0)))
            return TweakState.Changed;
        return MemoryExtraValues.Take(2).Any(v => ValueExists(Registry.LocalMachine, path, v)) ? TweakState.Changed : TweakState.Default;
    }

    private static TweakState DetectHpet()
    {
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var devices = root.OpenSubKey($@"{Current}\Enum\ACPI\PNP0103");
        if (devices is null)
            return TweakState.Default;
        foreach (var name in devices.GetSubKeyNames())
        {
            using var device = devices.OpenSubKey(name);
            if (device?.GetValue("ConfigFlags") is int flags && (flags & 0x1) != 0)
                return TweakState.Changed; // CONFIGFLAG_DISABLED
        }
        return TweakState.Default;
    }

    private static TweakState DetectBcdedit()
    {
        var (exitCode, output) = Capture("bcdedit.exe", "/enum", "{current}");
        if (exitCode != 0)
            return TweakState.Unknown; // Normal kullanıcı BCD'yi okuyamaz.
        return BcdTweakRegex().IsMatch(output) ? TweakState.Changed : TweakState.Default;
    }

    private static TweakState DetectAutoTuning()
    {
        // netsh çıktısı Windows diline göre değişir; PowerShell nesnesi dilden bağımsızdır.
        var (exitCode, output) = Capture(PowerShell, "-NoProfile", "-NonInteractive", "-Command",
            "(Get-NetTCPSetting -SettingName Internet).AutoTuningLevelLocal");
        if (exitCode != 0 || output.Trim().Length == 0)
            return TweakState.Unknown;
        return output.Trim().Equals("Normal", StringComparison.OrdinalIgnoreCase) ? TweakState.Default : TweakState.Changed;
    }

    [GeneratedRegex("useplatformclock|disabledynamictick|useplatformtick|tscsyncpolicy", RegexOptions.IgnoreCase)]
    private static partial Regex BcdTweakRegex();

    private static TweakState ChangedUnless(string relative, string name, int expected)
    {
        var (current, control001) = Both(relative, name);
        return current is not null && current != expected || control001 is not null && control001 != expected
            ? TweakState.Changed : TweakState.Default;
    }

    /// <summary>Değeri hem CurrentControlSet hem ControlSet001 altında okur (RepairBadTweaks gibi).</summary>
    private static (int? Current, int? Control001) Both(string relative, string name) =>
        (Dword(Registry.LocalMachine, $@"{Current}\{relative}", name), Dword(Registry.LocalMachine, $@"{Control001}\{relative}", name));

    private static int? Dword(RegistryKey hive, string path, string name)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(hive == Registry.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = root.OpenSubKey(path);
            return key?.GetValue(name) is int value ? value : null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    private static bool ValueExists(RegistryKey hive, string path, string name)
    {
        using var root = RegistryKey.OpenBaseKey(hive == Registry.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = root.OpenSubKey(path);
        return key?.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase) == true;
    }

    private static bool KeyExists(RegistryKey hive, string path)
    {
        using var root = RegistryKey.OpenBaseKey(hive == Registry.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = root.OpenSubKey(path);
        return key is not null;
    }

    private static (int ExitCode, string Output) Capture(string fileName, params string[] arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var argument in arguments)
                startInfo.ArgumentList.Add(argument);
            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            if (!process.WaitForExit(30_000))
            {
                process.Kill(entireProcessTree: true);
                return (-1, "");
            }
            return (process.ExitCode, output);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return (-1, "");
        }
    }

    private static RepairStep Step(string fileName, params string[] arguments) => new(fileName, arguments);

    private static RepairStep Cmd(params string[] arguments) => new("cmd.exe", ["/c", .. arguments], ContinueOnError: true);

    private static RepairStep Ps(string command) =>
        new(PowerShell, ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", command]);

    private static RepairStep RegDelete(string key, string value) =>
        new("reg.exe", ["delete", key, "/v", value, "/f"], ContinueOnError: true);

    private static IEnumerable<RepairStep> RegAddBoth(string relative, string name, int value) =>
        new[] { Current, Control001 }.Select(set =>
            Step("reg.exe", "add", $@"HKLM\{set}\{relative}", "/v", name, "/t", "REG_DWORD", "/d", value.ToString(System.Globalization.CultureInfo.InvariantCulture), "/f"));

    private static IEnumerable<RepairStep> RegDeleteBoth(string relative, string name) =>
        new[] { Current, Control001 }.Select(set => RegDelete($@"HKLM\{set}\{relative}", name));

    private static IEnumerable<RepairStep> StopServices(params string[] names) =>
        names.Select(n => Step("net.exe", "stop", n, "/y") with { ContinueOnError = true });

    private static IEnumerable<RepairStep> StartServices(params string[] names) =>
        names.Select(n => Step("net.exe", "start", n) with { ContinueOnError = true });
}
