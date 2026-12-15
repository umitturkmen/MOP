using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.App.Controls;
using Mop.Core.Abstractions;
using Mop.Core.Cleaning;
using Mop.Core.DiskAnalysis;
using Mop.Core.Features;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Programs;
using Mop.Core.Repair;
using Mop.Core.Safety;
using Mop.Core.Startup;

namespace Mop.App.ViewModels;

public sealed partial class ScanStepStatus(string title) : ObservableObject
{
    public string Title { get; } = title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IconGlyph))]
    public partial int State { get; set; } // 0: bekliyor, 1: aktif, 2: bitti

    public string IconGlyph => State switch
    {
        2 => "\uE73E", // CheckMark
        1 => "\uE895", // Sync
        _ => "\uEA3A", // RadioBtnOff
    };
}

public sealed record HomeDriveSummary(string Name, string FreeText, string PctText, double UsedFraction);

public sealed partial class HomeViewModel : PageViewModel
{
    private readonly SystemSummary _summary;
    private readonly Action<PageViewModel> _navigate;
    private CancellationTokenSource? _cts;

    public HomeViewModel(ISystemInfo systemInfo, ScanResultsViewModel results, Action<PageViewModel> navigate) : base("home", "\uE80F")
    {
        _summary = systemInfo.GetSummary();
        Results = results;
        _navigate = navigate;
        RefreshStorageRings(cleanableBytes: 0, largeFileBytes: 0);
    }

    public ScanResultsViewModel Results { get; }

    public string OsName => _summary.OsName;
    public string OsVersion => _summary.OsVersion;
    public string Architecture => _summary.Architecture;
    public string MachineName => _summary.MachineName;
    public string AdminStatus => Loc.T(_summary.IsElevated ? "home.admin.yes" : "home.admin.no");

    // --- F3 Sağ 3-Katmanlı Çok Renkli Halka Sahnesi Verileri ---
    [ObservableProperty] public partial IReadOnlyList<HomeDriveSummary> FixedDrives { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<RingSegment> RingSegments { get; private set; } = [];
    [ObservableProperty] public partial string DrivesBadgeText { get; private set; } = "";
    [ObservableProperty] public partial string RingCenterTitle { get; private set; } = "";
    [ObservableProperty] public partial string RingCenterSubtitle { get; private set; } = "";
    [ObservableProperty] public partial string LegendUsedText { get; private set; } = "";
    [ObservableProperty] public partial string LegendFreeText { get; private set; } = "";
    [ObservableProperty] public partial string LegendCleanText { get; private set; } = "—";
    [ObservableProperty] public partial string LegendLargeText { get; private set; } = "—";

    private static readonly Color[] DrivePalette =
    [
        Color.Parse("#06B6D4"), // C: Camgöbeği
        Color.Parse("#EC4899"), // D: Gül
        Color.Parse("#6366F1"), // F: İndigo
        Color.Parse("#84CC16"), // G: Limon
        Color.Parse("#EAB308"), // U: Altın
        Color.Parse("#14B8A6"), // Ek sürücüler
    ];

    public void HandleRingClick(RingSegment seg)
    {
        if (HasScanned && seg.Key is "cleanup" or "largefiles" or "programs" or "health_warn")
        {
            Results.SelectScopeByKey(seg.Key == "health_warn" ? "repair" : seg.Key);
            _navigate(Results);
            return;
        }
        var targetKey = seg.Key switch
        {
            "cleanup" => "cleanup",
            "programs" => "programs",
            "health_warn" or "health_ok" => "repair",
            _ => "disk",
        };
        var page = Modules.FirstOrDefault(m => m.Key == targetKey);
        if (page is not null)
            _navigate(page);
    }

    private void RefreshStorageRings(long cleanableBytes, long largeFileBytes, long programBytes = 0)
    {
        try
        {
            var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).ToList();
            FixedDrives = drives.Select(d =>
            {
                var usedFrac = d.TotalSize == 0 ? 0 : Math.Clamp(1.0 - (double)d.AvailableFreeSpace / d.TotalSize, 0, 1);
                return new HomeDriveSummary(
                    d.Name.TrimEnd('\\'),
                    Loc.T("f3.telemetry.free", ByteSize.Format(d.AvailableFreeSpace)),
                    $"{Math.Round(usedFrac * 100):0}%",
                    usedFrac);
            }).ToList();

            var total = drives.Sum(d => d.TotalSize);
            var free = drives.Sum(d => d.AvailableFreeSpace);
            var used = Math.Max(0, total - free);
            var otherUsed = Math.Max(0, used - cleanableBytes - largeFileBytes - programBytes);

            DrivesBadgeText = Loc.T("f3.rings.drives", ByteSize.Count(drives.Count));

            var segs = new List<RingSegment>();
            if (total > 0)
            {
                // Dış halka (Ring 0): Depolama kırılımı — 5 farklı renk
                if (otherUsed > 0)
                    segs.Add(new("used", Loc.T("f3.rings.legend.used"), ByteSize.Format(otherUsed), otherUsed, Color.Parse("#3B82F6"), 0));
                if (programBytes > 0)
                    segs.Add(new("programs", Loc.T("f3.rings.legend.programs"), ByteSize.Format(programBytes), programBytes, Color.Parse("#A855F7"), 0));
                if (largeFileBytes > 0)
                    segs.Add(new("largefiles", Loc.T("f3.rings.legend.large"), ByteSize.Format(largeFileBytes), largeFileBytes, Color.Parse("#F59E0B"), 0));
                if (cleanableBytes > 0)
                    segs.Add(new("cleanup", Loc.T("f3.rings.legend.clean"), ByteSize.Format(cleanableBytes), cleanableBytes, Color.Parse("#FF5C28"), 0));
                if (free > 0)
                    segs.Add(new("free", Loc.T("f3.rings.legend.free"), ByteSize.Format(free), free, Color.Parse("#22C55E"), 0));

                // Orta halka (Ring 1): Her sabit sürücü kendi renginde
                for (var i = 0; i < drives.Count; i++)
                {
                    var d = drives[i];
                    var usedPct = d.TotalSize == 0 ? 0 : (int)Math.Round((1.0 - (double)d.AvailableFreeSpace / d.TotalSize) * 100);
                    var name = d.Name.TrimEnd('\\');
                    segs.Add(new($"drive:{name}", Loc.T("f3.rings.drive", name), $"{usedPct}% ({ByteSize.Format(d.AvailableFreeSpace)})",
                        Math.Max(1, d.TotalSize), DrivePalette[i % DrivePalette.Length], 1));
                }

                // İç halka (Ring 2): Sistem doluluk / sağlık dengesi
                segs.Add(new("health_ok", Loc.T("f3.rings.legend.health_ok"), ByteSize.Format(free), Math.Max(1, free), Color.Parse("#10B981"), 2));
                segs.Add(new("health_warn", Loc.T("f3.rings.legend.health_warn"), ByteSize.Format(used), Math.Max(1, used), Color.Parse("#F43F5E"), 2));

                RingCenterTitle = cleanableBytes > 0 ? ByteSize.Format(cleanableBytes) : ByteSize.Format(free);
                RingCenterSubtitle = cleanableBytes > 0
                    ? Loc.T("f3.rings.within", ByteSize.Format(total))
                    : Loc.T("f3.rings.within", ByteSize.Format(total));
            }
            RingSegments = segs;
            LegendUsedText = ByteSize.Format(otherUsed);
            LegendFreeText = ByteSize.Format(free);
            LegendCleanText = cleanableBytes > 0 ? ByteSize.Format(cleanableBytes) : "—";
            LegendLargeText = largeFileBytes > 0 ? ByteSize.Format(largeFileBytes) : "—";
        }
        catch (Exception)
        {
        }
    }

    /// <summary>Ana sayfada listelenen modüller (ana pencere doldurur).</summary>
    public IReadOnlyList<PageViewModel> Modules { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScanned), nameof(HeroTitle), nameof(HeroText))]
    public partial bool IsScanning { get; private set; }

    [ObservableProperty]
    public partial double ScanProgress { get; private set; }

    [ObservableProperty]
    public partial string? ScanStatus { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasScanned), nameof(HeroTitle), nameof(HeroText))]
    public partial long? LastCleanableBytes { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeroTitle), nameof(HeroText))]
    public partial int LastFindingCount { get; private set; }

    public ObservableCollection<ScanStepStatus> ScanSteps { get; } = [];

    public bool HasScanned => LastCleanableBytes is not null && !IsScanning;

    public string HeroTitle => LastCleanableBytes switch
    {
        null => Loc.T("home.hero.title"),
        0 when LastFindingCount == 0 => Loc.T("home.hero.clean"),
        var bytes => Loc.T("home.hero.found", ByteSize.Format(bytes.Value)),
    };

    public string HeroText => LastCleanableBytes is not null
        ? Loc.T("scan.home.done", ByteSize.Count(LastFindingCount), ByteSize.Format(LastCleanableBytes.Value))
        : Loc.T("home.hero.text");

    [RelayCommand]
    public async Task ScanAsync()
    {
        if (IsScanning)
            return;

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        IsScanning = true;
        ScanProgress = 0.02;
        ScanSteps.Clear();
        ScanStepStatus[] steps =
        [
            new(Loc.T("scan.step.cleanup")),
            new(Loc.T("scan.step.repair")),
            new(Loc.T("scan.step.disk")),
            new(Loc.T("scan.step.programs")),
            new(Loc.T("scan.step.startup")),
            new(Loc.T("scan.step.privacy")),
            new(Loc.T("scan.step.hardware")),
        ];
        foreach (var s in steps)
            ScanSteps.Add(s);

        var scopes = new List<ScanScopeGroup>();

        void SetProgress(double v) => Dispatcher.UIThread.Post(() => { if (v > ScanProgress) ScanProgress = v; });
        void SetStatus(string s) => Dispatcher.UIThread.Post(() => ScanStatus = s);

        try
        {
            // 1. Temizlik & Önbellekler (%2 -> %36)
            steps[0].State = 1;
            ScanStatus = steps[0].Title;
            var cleanupFindings = await ScanCleanupAsync(p => SetProgress(0.02 + p * 0.34), SetStatus, ct);
            scopes.Add(new ScanScopeGroup("cleanup", Loc.T("scan.scope.cleanup"), "\uEA99", cleanupFindings));
            steps[0].State = 2;
            ScanProgress = 0.36;

            // 2. Onarım, Zararlı Ayarlar ve Çökmeler (%36 -> %46)
            ct.ThrowIfCancellationRequested();
            steps[1].State = 1;
            ScanStatus = steps[1].Title;
            var repairFindings = await ScanRepairAsync(p => SetProgress(0.36 + p * 0.10), ct);
            scopes.Add(new ScanScopeGroup("repair", Loc.T("scan.scope.repair"), "\uE90F", repairFindings));
            steps[1].State = 2;
            ScanProgress = 0.46;

            // 3. Disk Doluluğu, Kırık Kısayollar ve Büyük Dosyalar (%46 -> %70)
            ct.ThrowIfCancellationRequested();
            steps[2].State = 1;
            ScanStatus = steps[2].Title;
            var (diskFindings, largeFileFindings) = await ScanDiskAsync(p => SetProgress(0.46 + p * 0.24), ct);
            scopes.Add(new ScanScopeGroup("disk", Loc.T("scan.scope.disk"), "\uEDA2", diskFindings));
            scopes.Add(new ScanScopeGroup("largefiles", Loc.T("scan.scope.largefiles"), "\uE8B7", largeFileFindings));
            steps[2].State = 2;
            ScanProgress = 0.70;

            // 4. Program Analizi (Bloatware + Eksik Kaldırıcılar) (%70 -> %83)
            ct.ThrowIfCancellationRequested();
            steps[3].State = 1;
            ScanStatus = steps[3].Title;
            ScanProgress = 0.74;
            var programFindings = await ScanProgramsAsync(ct);
            scopes.Add(new ScanScopeGroup("programs", Loc.T("scan.scope.programs"), "\uE71D", programFindings));
            steps[3].State = 2;
            ScanProgress = 0.83;

            // 5. Başlangıç Öğeleri (%83 -> %89)
            ct.ThrowIfCancellationRequested();
            steps[4].State = 1;
            ScanStatus = steps[4].Title;
            var startupFindings = await ScanStartupAsync(ct);
            scopes.Add(new ScanScopeGroup("startup", Loc.T("scan.scope.startup"), "\uE7E8", startupFindings));
            steps[4].State = 2;
            ScanProgress = 0.89;

            // 6. Gizlilik & Riskli Windows Özellikleri (%89 -> %96)
            ct.ThrowIfCancellationRequested();
            steps[5].State = 1;
            ScanStatus = steps[5].Title;
            var privacyFindings = await ScanPrivacyAndFeaturesAsync(ct);
            scopes.Add(new ScanScopeGroup("privacy", Loc.T("scan.scope.privacy"), "\uE72E", privacyFindings));
            steps[5].State = 2;
            ScanProgress = 0.96;

            // 7. Donanım & SMART Özeti (%96 -> %100)
            ct.ThrowIfCancellationRequested();
            steps[6].State = 1;
            ScanStatus = steps[6].Title;
            var hardwareFindings = await ScanHardwareAsync(ct);
            scopes.Add(new ScanScopeGroup("hardware", Loc.T("scan.scope.hardware"), "\uE950", hardwareFindings));
            steps[6].State = 2;
            ScanProgress = 1.0;

            await Task.Delay(350, ct);

            Results.LoadReport(scopes);
            LastCleanableBytes = Results.CleanableBytes;
            LastFindingCount = Results.TotalFindings;
            RefreshStorageRings(Results.CleanableBytes, Results.LargeFileBytes, Results.ProgramBytes);
            _navigate(Results);
        }
        catch (OperationCanceledException)
        {
            ScanStatus = null;
        }
        catch (Exception ex)
        {
            Log.Error("Full system scan failed.", ex);
            ScanStatus = ex.Message;
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand]
    private void CancelScan() => _cts?.Cancel();

    [RelayCommand]
    private void OpenResults() => _navigate(Results);

    [RelayCommand]
    private void Open(PageViewModel page) => _navigate(page);

    private static async Task<IReadOnlyList<ScanFindingItem>> ScanCleanupAsync(Action<double> reportProgress, Action<string> reportStatus, CancellationToken ct)
    {
        var list = new List<ScanFindingItem>();
        reportProgress(0.08);
        var detected = await Task.Run(Services.Cleanup.Detected, ct);
        reportProgress(0.18);
        var allOptions = detected
            .SelectMany(c => c.Options.Select(o => (Cleaner: c, Option: o)))
            .ToList();
        var total = Math.Max(1, allOptions.Count);
        var done = 0;
        var progress = new Progress<string>(label =>
        {
            var current = Interlocked.Increment(ref done);
            reportProgress(0.18 + Math.Min(1.0, (double)current / total) * 0.82);
            reportStatus(label);
        });
        var results = await Services.Cleanup.AnalyzeAsync(allOptions, progress, ct);

        foreach (var scan in results.OrderByDescending(r => r.Bytes))
        {
            if (scan.Bytes <= 0 && scan.ItemCount <= 0)
                continue;
            var safety = SafetyClassifier.ForCleaner(scan.Cleaner, scan.Option);
            var appLabel = Loc.TryT($"cleaner.{scan.Cleaner.Id}") ?? scan.Cleaner.Label;
            var optLabel = Loc.TryT($"cleaner.{scan.Cleaner.Id}.{scan.Option.Id}") ?? Loc.TryT($"option.{scan.Option.Id}") ?? scan.Option.Label;
            list.Add(new ScanFindingItem(
                ScanFindingKind.CleanupOption,
                $"{appLabel} — {optLabel}",
                Loc.T("cleanup.items", ByteSize.Count(scan.ItemCount)),
                safety,
                isChecked: safety.Level == SafetyLevel.Safe,
                bytes: scan.Bytes,
                payload: scan));
        }
        return list;
    }

    private static async Task<IReadOnlyList<ScanFindingItem>> ScanRepairAsync(Action<double> reportProgress, CancellationToken ct)
    {
        var list = new List<ScanFindingItem>();
        await Task.Run(() =>
        {
            var checks = Services.Repair.Platform.TweakChecks;
            for (var i = 0; i < checks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var check = checks[i];
                if (check.Detect() == TweakState.Changed)
                {
                    var title = Loc.T($"repair.tweak.{check.Id}");
                    list.Add(new ScanFindingItem(
                        ScanFindingKind.RepairBadTweak,
                        title,
                        Loc.T($"repair.tweak.{check.Id}.desc"),
                        new SafetyRating(SafetyLevel.Safe, Loc.T("safety.repair.safe", title)),
                        isChecked: true,
                        badgeText: Loc.T("repair.state.Changed"),
                        payload: check));
                }
                reportProgress((i + 1) / (double)Math.Max(1, checks.Count) * 0.65);
            }
        }, ct);

        try
        {
            var crashes = await Services.Crashes.ReadAsync(90, ct);
            reportProgress(0.85);
            if (crashes is { SystemCrashes.Count: > 0 })
            {
                var first = crashes.SystemCrashes[0];
                list.Add(new ScanFindingItem(
                    ScanFindingKind.InfoOnly,
                    Loc.T("scan.crash.found", ByteSize.Count(crashes.SystemCrashes.Count)),
                    $"{first.Time:g}  •  {first.Code ?? first.Kind.ToString()}",
                    new SafetyRating(SafetyLevel.Preference, Loc.T("crash.lead")),
                    isChecked: false));
            }
        }
        catch (Exception)
        {
        }

        // Tüm görünür sistem bakım ve onarım görevleri (varsayılan seçili değil; kullanıcı seçebilir)
        foreach (var task in Services.Repair.Platform.Tasks.Where(t => !t.Hidden && t.Category != RepairCategory.Troubleshoot))
        {
            var safety = SafetyClassifier.ForRepair(task);
            list.Add(new ScanFindingItem(
                ScanFindingKind.RepairTask,
                Loc.T($"repair.task.{task.Id}"),
                Loc.T($"repair.task.{task.Id}.desc"),
                safety,
                isChecked: false,
                payload: task));
        }
        reportProgress(1.0);
        return list;
    }

    private static Task<(IReadOnlyList<ScanFindingItem> Disk, IReadOnlyList<ScanFindingItem> LargeFiles)> ScanDiskAsync(Action<double> reportProgress, CancellationToken ct) =>
        Task.Run<(IReadOnlyList<ScanFindingItem>, IReadOnlyList<ScanFindingItem>)>(() =>
    {
        var list = new List<ScanFindingItem>();
        var largeFiles = new List<ScanFindingItem>();
        var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).ToList();
        foreach (var drive in drives)
        {
            ct.ThrowIfCancellationRequested();
            var usedPct = drive.TotalSize == 0 ? 0 : (int)Math.Round((1.0 - (double)drive.AvailableFreeSpace / drive.TotalSize) * 100);
            var level = usedPct >= 90 ? SafetyLevel.Risky : usedPct >= 75 ? SafetyLevel.Preference : SafetyLevel.Safe;
            var text = Loc.T("scan.disk.drive_usage", drive.Name.TrimEnd('\\'), usedPct, ByteSize.Format(drive.AvailableFreeSpace), ByteSize.Format(drive.TotalSize));
            list.Add(new ScanFindingItem(
                ScanFindingKind.InfoOnly,
                text,
                null,
                new SafetyRating(level, text),
                isChecked: false,
                badgeText: $"{usedPct}%"));
        }
        reportProgress(0.15);

        var folders = new[]
        {
            Environment.SpecialFolder.DesktopDirectory,
            Environment.SpecialFolder.CommonDesktopDirectory,
            Environment.SpecialFolder.StartMenu,
            Environment.SpecialFolder.CommonStartMenu,
        }.Select(Environment.GetFolderPath).Where(f => f.Length > 0);

        var broken = BrokenShortcuts.Find(folders.SelectMany(BrokenShortcuts.ShortcutsIn)).Take(50);
        foreach (var b in broken)
        {
            ct.ThrowIfCancellationRequested();
            list.Add(new ScanFindingItem(
                ScanFindingKind.BrokenShortcut,
                Loc.T("scan.disk.broken_lnk", Path.GetFileName(b.Path)),
                b.Path,
                new SafetyRating(SafetyLevel.Safe, Loc.T("safety.leftover.shortcut", Path.GetFileName(b.Path))),
                isChecked: true,
                payload: b.Path));
        }
        reportProgress(0.30);

        // Tüm sabit disklerdeki en büyük dosyalar (>= 500 MB, ayrı grupta, hiçbiri varsayılan seçili değil)
        foreach (var (path, size) in FindLargeFilesAcrossDrives(drives, minBytes: 500L * 1024 * 1024, maxCount: 40, p => reportProgress(0.30 + p * 0.70), ct))
        {
            var fileName = Path.GetFileName(path);
            largeFiles.Add(new ScanFindingItem(
                ScanFindingKind.LargeFile,
                fileName,
                path,
                new SafetyRating(SafetyLevel.Preference, Loc.T("scan.disk.large_file.reason", fileName, ByteSize.Format(size))),
                isChecked: false,
                bytes: size,
                payload: path));
        }
        return (list, largeFiles);
    }, ct);

    private static List<(string Path, long Size)> FindLargeFilesAcrossDrives(IReadOnlyList<DriveInfo> drives, long minBytes, int maxCount, Action<double> reportProgress, CancellationToken ct)
    {
        var skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Windows", "$Recycle.Bin", "System Volume Information", "Recovery", "PerfLogs",
            "ProgramData", "Config.Msi", "MSOCache", "WindowsApps", "WinSxS",
        };
        var skipFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log.tmp",
        };

        var bag = new System.Collections.Concurrent.ConcurrentBag<(string Path, long Size)>();
        var deadline = DateTime.UtcNow.AddSeconds(12);
        var finishedDrives = 0;

        Parallel.ForEach(drives, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Min(4, Math.Max(1, drives.Count)) }, drive =>
        {
            var stack = new Stack<(string Dir, int Depth)>();
            stack.Push((drive.RootDirectory.FullName, 0));
            while (stack.Count > 0 && !ct.IsCancellationRequested && DateTime.UtcNow < deadline)
            {
                var (dir, depth) = stack.Pop();
                if (depth > 8)
                    continue;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(dir))
                    {
                        if (ct.IsCancellationRequested || DateTime.UtcNow >= deadline)
                            break;
                        var name = Path.GetFileName(file);
                        if (skipFiles.Contains(name))
                            continue;
                        try
                        {
                            var info = new FileInfo(file);
                            if (info.Length >= minBytes && !info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                                bag.Add((file, info.Length));
                        }
                        catch (Exception)
                        {
                        }
                    }

                    foreach (var sub in Directory.EnumerateDirectories(dir))
                    {
                        var subName = Path.GetFileName(sub);
                        if (string.IsNullOrEmpty(subName) || skipDirs.Contains(subName) || subName.StartsWith('$'))
                            continue;
                        try
                        {
                            var attr = File.GetAttributes(sub);
                            if (attr.HasFlag(FileAttributes.ReparsePoint))
                                continue;
                            stack.Push((sub, depth + 1));
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                catch (Exception)
                {
                }
            }
            var done = Interlocked.Increment(ref finishedDrives);
            reportProgress((double)done / Math.Max(1, drives.Count));
        });

        return bag.OrderByDescending(x => x.Size).Take(maxCount).ToList();
    }

    private static async Task<IReadOnlyList<ScanFindingItem>> ScanProgramsAsync(CancellationToken ct)
    {
        var list = new List<ScanFindingItem>();
        var apps = await Services.Apps.ListAsync(ct);
        foreach (var app in apps)
        {
            if (app.IsSystemComponent || app.IsUpdate)
                continue;
            if (app.Bloat is BloatRating.Safe or BloatRating.Optional)
            {
                var safety = SafetyClassifier.ForApp(app);
                list.Add(new ScanFindingItem(
                    ScanFindingKind.ProgramUninstall,
                    app.Name,
                    app.BloatNote ?? app.Publisher,
                    safety,
                    isChecked: false,
                    bytes: app.SizeBytes ?? 0,
                    badgeText: Loc.T($"programs.bloat.{app.Bloat}"),
                    payload: app));
            }
            else if (app.HasMissingUninstaller && !app.IsUnregistered)
            {
                var safety = SafetyClassifier.ForApp(app);
                list.Add(new ScanFindingItem(
                    ScanFindingKind.ProgramUninstall,
                    app.Name,
                    app.RegistryKeyPath ?? app.Publisher,
                    safety,
                    isChecked: false,
                    bytes: app.SizeBytes ?? 0,
                    badgeText: Loc.T("programs.bcu.cert.NotFound"),
                    payload: app));
            }
        }
        return list;
    }

    private static Task<IReadOnlyList<ScanFindingItem>> ScanStartupAsync(CancellationToken ct) => Task.Run<IReadOnlyList<ScanFindingItem>>(() =>
    {
        var list = new List<ScanFindingItem>();
        foreach (var item in Services.Startup.List().Where(i => i.Enabled && i.Source != StartupSource.ScheduledTask))
        {
            ct.ThrowIfCancellationRequested();
            var safety = SafetyClassifier.ForStartup(item);
            list.Add(new ScanFindingItem(
                ScanFindingKind.StartupDisable,
                item.Name,
                item.Command,
                safety,
                isChecked: false,
                badgeText: Loc.T($"startup.source.{item.Source}"),
                payload: item));
        }
        return list;
    }, ct);

    private static async Task<IReadOnlyList<ScanFindingItem>> ScanPrivacyAndFeaturesAsync(CancellationToken ct)
    {
        var list = new List<ScanFindingItem>();

        // Riskli açık Windows özellikleri (SMB1, PowerShell 2.0, Recall vb.)
        var states = await Services.Features.ReadStatesAsync(ct);
        if (states is not null)
        {
            foreach (var f in Services.Features.Catalog.Where(f => f.RecommendOff))
            {
                if (f.StateIn(states) == FeatureState.Enabled)
                {
                    var safety = SafetyClassifier.ForFeature(f);
                    list.Add(new ScanFindingItem(
                        ScanFindingKind.DisableRiskyFeature,
                        Loc.T($"features.{f.Id}"),
                        Loc.T($"features.{f.Id}.desc"),
                        safety,
                        isChecked: true,
                        payload: f));
                }
            }
        }

        // Uygulanmamış önerilen gizlilik ayarları
        await Task.Run(() =>
        {
            var svc = Services.Tweaks;
            foreach (var tweak in svc.Tweaks.Where(t => t.Recommended).Take(30))
            {
                ct.ThrowIfCancellationRequested();
                if (svc.IsApplied(tweak) == false)
                {
                    var safety = SafetyClassifier.ForTweak(tweak);
                    list.Add(new ScanFindingItem(
                        ScanFindingKind.PrivacyTweak,
                        tweak.Label,
                        tweak.Description,
                        safety,
                        isChecked: false,
                        payload: tweak));
                }
            }
        }, ct);

        return list;
    }

    private static async Task<IReadOnlyList<ScanFindingItem>> ScanHardwareAsync(CancellationToken ct)
    {
        var list = new List<ScanFindingItem>();
        try
        {
            var summary = await Services.Hardware.GetSummaryAsync(ct);
            if (summary is null)
                return list;
            foreach (var disk in summary.Disks)
            {
                ct.ThrowIfCancellationRequested();
                var ok = string.Equals(disk.Health, "Healthy", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(disk.Health);
                var statusText = ok ? Loc.T("scan.hw.smart_ok") : Loc.T("scan.hw.smart_warn");
                list.Add(new ScanFindingItem(
                    ScanFindingKind.InfoOnly,
                    disk.Name,
                    $"{ByteSize.Format(disk.SizeBytes)}  •  {disk.Health ?? statusText}",
                    new SafetyRating(ok ? SafetyLevel.Safe : SafetyLevel.Risky, $"{disk.Name}: {statusText}"),
                    isChecked: false,
                    badgeText: statusText));
            }
        }
        catch (Exception)
        {
        }
        return list;
    }
}
