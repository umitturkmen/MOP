using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.App.Controls;
using Mop.Core.Cleaning;
using Mop.Core.Features;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Programs;
using Mop.Core.Repair;
using Mop.Core.Safety;
using Mop.Core.Startup;
using Mop.Core.Tweaks;

namespace Mop.App.ViewModels;

public enum ScanFindingKind
{
    InfoOnly,
    CleanupOption,
    RepairBadTweak,
    RepairTask,
    BrokenShortcut,
    LargeFile,
    ProgramUninstall,
    StartupDisable,
    PrivacyTweak,
    DisableRiskyFeature,
}

public sealed partial class ScanFindingItem : ObservableObject
{
    public ScanFindingItem(
        ScanFindingKind kind,
        string title,
        string? subtitle,
        SafetyRating safety,
        bool isChecked,
        long bytes = 0,
        string? badgeText = null,
        object? payload = null)
    {
        Kind = kind;
        Title = title;
        Subtitle = subtitle;
        Safety = safety;
        IsChecked = kind != ScanFindingKind.InfoOnly && isChecked;
        Bytes = bytes;
        BadgeText = badgeText ?? (bytes > 0 ? ByteSize.Format(bytes) : "");
        Payload = payload;
    }

    public ScanFindingKind Kind { get; }
    public string Title { get; }
    public string? Subtitle { get; }
    public bool HasSubtitle => !string.IsNullOrWhiteSpace(Subtitle);
    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;
    public long Bytes { get; }
    public string BadgeText { get; }
    public bool CanSelect => Kind != ScanFindingKind.InfoOnly;
    public object? Payload { get; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public sealed partial class ScanScopeGroup : ObservableObject
{
    public ScanScopeGroup(string key, string title, string icon, IReadOnlyList<ScanFindingItem> items)
    {
        Key = key;
        Title = title;
        Icon = icon;
        Items = items;
    }

    public string Key { get; }
    public string Title { get; }
    public string Icon { get; }
    public IReadOnlyList<ScanFindingItem> Items { get; }
    public bool IsEmpty => Items.Count == 0;
    public string CountText => Loc.T("scan.scope.count", ByteSize.Count(Items.Count));
    public long TotalBytes => Items.Sum(i => i.Bytes);
    public string BytesText => TotalBytes > 0 ? ByteSize.Format(TotalBytes) : "";

    [ObservableProperty]
    public partial int SelectedCount { get; set; }

    public void RefreshCounts() => SelectedCount = Items.Count(i => i.IsChecked);
}

public sealed partial class ScanResultsViewModel : PageViewModel
{
    private readonly Action _rescan;

    public ScanResultsViewModel(Action rescan) : base("scanresults", "\uE9D9")
    {
        _rescan = rescan;
    }

    [ObservableProperty]
    public partial IReadOnlyList<ScanScopeGroup> Scopes { get; private set; } = [];

    [ObservableProperty]
    public partial ScanScopeGroup? SelectedScope { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedCommand), nameof(RescanCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial bool IsConfirming { get; private set; }

    [ObservableProperty]
    public partial string? ConfirmText { get; private set; }

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial string SummaryText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApplyButtonText))]
    [NotifyCanExecuteChangedFor(nameof(ApplySelectedCommand))]
    public partial int SelectedCount { get; private set; }

    public string ApplyButtonText => Loc.T("scan.apply", ByteSize.Count(SelectedCount));

    public long CleanableBytes { get; private set; }
    public long LargeFileBytes { get; private set; }
    public long ProgramBytes { get; private set; }
    public int TotalFindings { get; private set; }

    // --- F3 Sağ 3-Katmanlı Çok Renkli Halka Paneli Verileri ---
    [ObservableProperty] public partial IReadOnlyList<RingSegment> RingSegments { get; private set; } = [];
    [ObservableProperty] public partial string DrivesBadgeText { get; private set; } = "";
    [ObservableProperty] public partial string RingCenterTitle { get; private set; } = "";
    [ObservableProperty] public partial string RingCenterSubtitle { get; private set; } = "";
    [ObservableProperty] public partial string LegendUsedText { get; private set; } = "";
    [ObservableProperty] public partial string LegendFreeText { get; private set; } = "";
    [ObservableProperty] public partial string LegendCleanText { get; private set; } = "";
    [ObservableProperty] public partial string LegendLargeText { get; private set; } = "";

    private static readonly Color[] DrivePalette =
    [
        Color.Parse("#06B6D4"),
        Color.Parse("#EC4899"),
        Color.Parse("#6366F1"),
        Color.Parse("#84CC16"),
        Color.Parse("#EAB308"),
        Color.Parse("#14B8A6"),
    ];

    public void SelectScopeByKey(string key)
    {
        var match = Scopes.FirstOrDefault(s => s.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            SelectedScope = match;
    }

    public void HandleRingClick(RingSegment seg)
    {
        var scopeKey = seg.Key switch
        {
            "cleanup" => "cleanup",
            "largefiles" => "largefiles",
            "programs" => "programs",
            "health_warn" => "repair",
            _ when seg.Key.StartsWith("drive:", StringComparison.Ordinal) => "disk",
            _ => "disk",
        };
        SelectScopeByKey(scopeKey);
    }

    public void LoadReport(IReadOnlyList<ScanScopeGroup> scopes)
    {
        foreach (var scope in scopes)
        {
            foreach (var item in scope.Items)
            {
                item.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ScanFindingItem.IsChecked))
                    {
                        scope.RefreshCounts();
                        RefreshSummary();
                    }
                };
            }
            scope.RefreshCounts();
        }

        Scopes = scopes;
        SelectedScope = scopes.FirstOrDefault(s => s.Items.Count > 0) ?? scopes.FirstOrDefault();
        Status = null;
        IsConfirming = false;
        RefreshSummary();
        RefreshRings();
    }

    private void RefreshSummary()
    {
        var all = Scopes.SelectMany(s => s.Items).ToList();
        TotalFindings = all.Count;
        CleanableBytes = all.Where(i => i.Kind == ScanFindingKind.CleanupOption).Sum(i => i.Bytes);
        LargeFileBytes = all.Where(i => i.Kind == ScanFindingKind.LargeFile).Sum(i => i.Bytes);
        ProgramBytes = all.Where(i => i.Kind == ScanFindingKind.ProgramUninstall).Sum(i => i.Bytes);
        SelectedCount = all.Count(i => i.IsChecked);
        SummaryText = Loc.T("scan.summary", ByteSize.Count(TotalFindings), ByteSize.Format(CleanableBytes), ByteSize.Count(SelectedCount));
    }

    private void RefreshRings()
    {
        try
        {
            var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).ToList();
            var total = drives.Sum(d => d.TotalSize);
            var free = drives.Sum(d => d.AvailableFreeSpace);
            var used = Math.Max(0, total - free);
            var otherUsed = Math.Max(0, used - CleanableBytes - LargeFileBytes - ProgramBytes);

            DrivesBadgeText = Loc.T("f3.rings.drives", ByteSize.Count(drives.Count));
            var segs = new List<RingSegment>();
            if (total > 0)
            {
                if (otherUsed > 0)
                    segs.Add(new("used", Loc.T("f3.rings.legend.used"), ByteSize.Format(otherUsed), otherUsed, Color.Parse("#3B82F6"), 0));
                if (ProgramBytes > 0)
                    segs.Add(new("programs", Loc.T("f3.rings.legend.programs"), ByteSize.Format(ProgramBytes), ProgramBytes, Color.Parse("#A855F7"), 0));
                if (LargeFileBytes > 0)
                    segs.Add(new("largefiles", Loc.T("f3.rings.legend.large"), ByteSize.Format(LargeFileBytes), LargeFileBytes, Color.Parse("#F59E0B"), 0));
                if (CleanableBytes > 0)
                    segs.Add(new("cleanup", Loc.T("f3.rings.legend.clean"), ByteSize.Format(CleanableBytes), CleanableBytes, Color.Parse("#FF5C28"), 0));
                if (free > 0)
                    segs.Add(new("free", Loc.T("f3.rings.legend.free"), ByteSize.Format(free), free, Color.Parse("#22C55E"), 0));

                for (var i = 0; i < drives.Count; i++)
                {
                    var d = drives[i];
                    var usedPct = d.TotalSize == 0 ? 0 : (int)Math.Round((1.0 - (double)d.AvailableFreeSpace / d.TotalSize) * 100);
                    var name = d.Name.TrimEnd('\\');
                    segs.Add(new($"drive:{name}", Loc.T("f3.rings.drive", name), $"{usedPct}% ({ByteSize.Format(d.AvailableFreeSpace)})",
                        Math.Max(1, d.TotalSize), DrivePalette[i % DrivePalette.Length], 1));
                }

                var safeCount = Scopes.SelectMany(s => s.Items).Count(i => i.SafetyLevel == SafetyLevel.Safe);
                var warnCount = Math.Max(1, Scopes.SelectMany(s => s.Items).Count(i => i.SafetyLevel != SafetyLevel.Safe));
                segs.Add(new("cleanup", Loc.T("safety.level.Safe"), ByteSize.Count(safeCount), Math.Max(1, safeCount), Color.Parse("#10B981"), 2));
                segs.Add(new("health_warn", Loc.T("f3.rings.legend.health_warn"), ByteSize.Count(warnCount), warnCount, Color.Parse("#F43F5E"), 2));

                RingCenterTitle = ByteSize.Format(CleanableBytes);
                RingCenterSubtitle = Loc.T("f3.rings.within", ByteSize.Format(total));
            }
            RingSegments = segs;
            LegendUsedText = ByteSize.Format(otherUsed);
            LegendFreeText = ByteSize.Format(free);
            LegendCleanText = ByteSize.Format(CleanableBytes);
            LegendLargeText = ByteSize.Format(LargeFileBytes);
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand]
    private void SelectSafeOnly()
    {
        foreach (var item in Scopes.SelectMany(s => s.Items))
            item.IsChecked = item.CanSelect && item.SafetyLevel == SafetyLevel.Safe;
        foreach (var scope in Scopes)
            scope.RefreshCounts();
        RefreshSummary();
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var item in Scopes.SelectMany(s => s.Items))
            item.IsChecked = false;
        foreach (var scope in Scopes)
            scope.RefreshCounts();
        RefreshSummary();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Rescan() => _rescan();

    private bool CanApply() => IsIdle && SelectedCount > 0;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private void ApplySelected()
    {
        ConfirmText = Loc.T("scan.confirm", ByteSize.Count(SelectedCount));
        IsConfirming = true;
    }

    [RelayCommand]
    private void CancelApply() => IsConfirming = false;

    [RelayCommand]
    private async Task ConfirmApplyAsync()
    {
        IsConfirming = false;
        IsBusy = true;
        var chosen = Scopes.SelectMany(s => s.Items).Where(i => i.IsChecked).ToList();
        var applied = 0;
        var skipped = 0;

        try
        {
            // 1. Temizlik seçenekleri (toplu tek çağrıda)
            var cleanupItems = chosen.Where(i => i.Kind == ScanFindingKind.CleanupOption).ToList();
            if (cleanupItems.Count > 0)
            {
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, Loc.T("scan.scope.cleanup"));
                var scanResults = cleanupItems.Select(i => i.Payload).OfType<OptionScanResult>().ToList();
                var report = await Services.Cleanup.CleanAsync(scanResults);
                applied += cleanupItems.Count;
                foreach (var ci in cleanupItems)
                    ci.IsChecked = false;
            }

            // 2. Bozuk ayarlar + onarım görevleri + riskli Windows özellikleri kapatma (tek RepairRequest)
            var repairTweaks = chosen.Where(i => i.Kind == ScanFindingKind.RepairBadTweak).ToList();
            var repairTasks = chosen.Where(i => i.Kind == ScanFindingKind.RepairTask).ToList();
            var riskyFeatures = chosen.Where(i => i.Kind == ScanFindingKind.DisableRiskyFeature).ToList();
            if (repairTweaks.Count > 0 || repairTasks.Count > 0 || riskyFeatures.Count > 0)
            {
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, Loc.T("scan.scope.repair"));
                var req = new RepairRequest
                {
                    TweakIds = repairTweaks.Select(i => i.Payload).OfType<TweakCheck>().Select(t => t.Id).ToList(),
                    TaskIds = repairTasks.Select(i => i.Payload).OfType<RepairTask>().Select(t => t.Id)
                        .Concat(riskyFeatures.Select(i => i.Payload).OfType<WindowsFeature>().Select(f => WindowsFeature.TaskId(f.Id, false)))
                        .ToList(),
                };
                var outcome = await Services.Repair.RunAsync(req, _ => { });
                if (outcome == RepairOutcome.Succeeded)
                {
                    applied += repairTweaks.Count + repairTasks.Count + riskyFeatures.Count;
                    foreach (var it in repairTweaks.Concat(repairTasks).Concat(riskyFeatures))
                        it.IsChecked = false;
                }
                else
                {
                    skipped += repairTweaks.Count + repairTasks.Count + riskyFeatures.Count;
                }
            }

            // 3. Kırık kısayollar ve seçilen büyük dosyalar (Geri Dönüşüm Kutusu'na)
            var diskFiles = chosen.Where(i => i.Kind is ScanFindingKind.BrokenShortcut or ScanFindingKind.LargeFile).ToList();
            if (diskFiles.Count > 0)
            {
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, Loc.T("scan.scope.disk"));
                var paths = diskFiles.Select(i => i.Payload).OfType<string>().ToList();
                if (Services.Files.MoveToRecycleBin(paths))
                {
                    applied += diskFiles.Count;
                    foreach (var b in diskFiles)
                        b.IsChecked = false;
                }
                else
                {
                    skipped += diskFiles.Count;
                }
            }

            // 4. Program kaldırma (bloatware / yetim)
            var apps = chosen.Where(i => i.Kind == ScanFindingKind.ProgramUninstall).ToList();
            foreach (var appItem in apps)
            {
                if (appItem.Payload is not InstalledApp app)
                    continue;
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, app.Name);
                if (await Services.Apps.UninstallAsync(app, quiet: true))
                {
                    applied++;
                    appItem.IsChecked = false;
                }
                else
                {
                    skipped++;
                }
            }

            // 5. Başlangıç öğelerini kapatma
            var startups = chosen.Where(i => i.Kind == ScanFindingKind.StartupDisable).ToList();
            foreach (var st in startups)
            {
                if (st.Payload is not StartupItem item)
                    continue;
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, item.Name);
                if (await Services.Startup.SetEnabledAsync(item, false))
                {
                    applied++;
                    st.IsChecked = false;
                }
                else
                {
                    skipped++;
                }
            }

            // 6. Gizlilik ayarları
            var tweaks = chosen.Where(i => i.Kind == ScanFindingKind.PrivacyTweak).ToList();
            if (tweaks.Count > 0)
            {
                Status = Loc.T("scan.applying", applied + 1, chosen.Count, Loc.T("scan.scope.privacy"));
                var req = new TweakRequest
                {
                    Apply = tweaks.Select(t => t.Payload).OfType<TweakDefinition>().Select(d => d.Id).ToList(),
                };
                var outcome = await Services.Tweaks.RunAsync(req);
                if (outcome == TweakOutcome.Succeeded)
                {
                    applied += tweaks.Count;
                    foreach (var t in tweaks)
                        t.IsChecked = false;
                }
                else
                {
                    skipped += tweaks.Count;
                }
            }

            foreach (var s in Scopes)
                s.RefreshCounts();
            RefreshSummary();
            Status = Loc.T("scan.done", ByteSize.Count(applied), ByteSize.Count(skipped));
        }
        catch (Exception ex)
        {
            Log.Error("Applying scan results failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
