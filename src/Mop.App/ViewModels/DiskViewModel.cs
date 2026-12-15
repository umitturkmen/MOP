using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Abstractions;
using Mop.Core.DiskAnalysis;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;

namespace Mop.App.ViewModels;

public sealed class DriveItem(DriveInfo drive)
{
    public string Path { get; } = drive.RootDirectory.FullName;
    public string Title { get; } = string.IsNullOrWhiteSpace(drive.VolumeLabel)
        ? drive.RootDirectory.FullName
        : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";
    public string SpaceText { get; } = Loc.T("disk.drive.space", ByteSize.Format(drive.AvailableFreeSpace), ByteSize.Format(drive.TotalSize));
    public double UsedFraction { get; } = drive.TotalSize == 0 ? 0 : 1 - (double)drive.AvailableFreeSpace / drive.TotalSize;
}

/// <summary>Seçili klasördeki bir satır: alt klasör ya da dosya.</summary>
public sealed partial class FolderEntry(string name, string path, long size, long parentSize, DiskNode? directory) : ObservableObject
{
    public string Name { get; } = name;
    public string Path { get; } = path;
    public long Size { get; } = size;
    public string SizeText { get; } = ByteSize.Format(size);
    public double Fraction { get; } = parentSize == 0 ? 0 : (double)size / parentSize;
    public DiskNode? Directory { get; } = directory;
    public bool IsDirectory => Directory is not null;
    public string Icon => IsDirectory ? "\uE8B7" : "\uE8A5";

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public sealed record BreadcrumbNode(string Label, DiskNode Node, bool IsLast);

public sealed partial class SelectablePath(string path, bool isChecked) : ObservableObject
{
    public string Path { get; } = path;

    [ObservableProperty]
    public partial bool IsChecked { get; set; } = isChecked;
}

public sealed class DuplicateGroupItem(DuplicateGroup group)
{
    public string Title { get; } = Loc.T("disk.dup.group", ByteSize.Count(group.Paths.Count), ByteSize.Format(group.Size), ByteSize.Format(group.Wasted));

    /// <summary>İlki korunur, diğerleri silinmek üzere işaretli gelir.</summary>
    public IReadOnlyList<SelectablePath> Paths { get; } = group.Paths.Select((p, i) => new SelectablePath(p, i > 0)).ToList();
}

public sealed record ExtensionItem(string Extension, string SizeText, string CountText, double Fraction);

public sealed record FileHealthRow(FileHealthIssue Issue)
{
    public string Path => Issue.Path;
    public string Detail => Issue.Detail;
    public string KindText { get; } = Loc.T($"disk.health.kind.{Issue.Kind}");
    public bool CanStripExif => Issue.Kind == FileIssueKind.HasExif;
}

public sealed class SimilarMediaGroupItem(SimilarMediaGroup group)
{
    public string Title { get; } = Loc.T("disk.similar.group", group.Label, ByteSize.Count(group.Paths.Count));
    public IReadOnlyList<SelectablePath> Paths { get; } = group.Paths.Select((p, i) => new SelectablePath(p, i > 0)).ToList();
}

public sealed record DeletedFileRow(DeletedFileEntry Entry, char DriveLetter)
{
    public string Name => Entry.Name;
    public string SizeText { get; } = ByteSize.Format(Entry.Size);
    public string RecordText { get; } = $"#{Entry.RecordNumber}";
}

public sealed partial class DiskViewModel : PageViewModel
{
    private const long DuplicateMinimum = 1024 * 1024;
    private readonly IFileActions _files;
    private readonly IMftScanner? _mft;
    private readonly IDeletedFileRecovery? _recovery;
    private CancellationTokenSource? _scan;

    public DiskViewModel(IFileActions files, IMftScanner? mft = null, IDeletedFileRecovery? recovery = null) : base("disk", "\uEDA2")
    {
        _files = files;
        _mft = mft;
        _recovery = recovery;
        Drives = DriveInfo.GetDrives()
            .Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable)
            .Select(d => new DriveItem(d))
            .ToList();
        DefaultNtfsDrive = Drives.FirstOrDefault()?.Path ?? @"C:\";
    }

    public string DefaultNtfsDrive { get; }
    public string MftButtonText => Loc.T("disk.mft.button", DefaultNtfsDrive.TrimEnd('\\'));

    public IReadOnlyList<DriveItem> Drives { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    public partial DiskNode? Root { get; private set; }

    public bool HasResult => Root is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(ScanMftCommand), nameof(FindDuplicatesCommand), nameof(CompressCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentPath), nameof(CanGoUp))]
    [NotifyCanExecuteChangedFor(nameof(GoUpCommand))]
    public partial DiskNode? Current { get; private set; }

    public string CurrentPath => Current?.FullPath ?? "";

    public bool CanGoUp => Current?.Parent is not null;

    [ObservableProperty]
    public partial IReadOnlyList<FolderEntry> Entries { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<BreadcrumbNode> Breadcrumbs { get; private set; } = [];

    [ObservableProperty]
    public partial string CurrentFolderTitle { get; private set; } = "";

    [ObservableProperty]
    public partial string CurrentFolderMeta { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTreemapView))]
    public partial bool IsBubbleView { get; set; } = true;

    public bool IsTreemapView => !IsBubbleView;

    [ObservableProperty]
    public partial int SelectionVersion { get; private set; }

    [ObservableProperty]
    public partial string? SelectedSummary { get; private set; }

    [ObservableProperty]
    public partial bool HasSelectedEntries { get; private set; }

    [ObservableProperty]
    public partial FolderEntry? SelectedEntry { get; set; }

    [ObservableProperty]
    public partial string? HoverText { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<FolderEntry> LargestFiles { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ExtensionItem> Extensions { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<SelectablePath> EmptyFolders { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<SelectablePath> EmptyFiles { get; private set; } = [];

    public ObservableCollection<DuplicateGroupItem> Duplicates { get; } = [];

    /// <summary>"Kim kullanıyor" sorgusunda dosyayı açık tutan süreçler.</summary>
    public ObservableCollection<LockingProcess> Lockers { get; } = [];

    [ObservableProperty]
    public partial string? LockStatus { get; private set; }

    private string? _lockedPath;

    public async Task FindLockersAsync(string path)
    {
        _lockedPath = path;
        Lockers.Clear();
        LockStatus = Loc.T("disk.locks.checking");
        var found = await Task.Run(() => _files.WhoIsUsing(path));
        foreach (var process in found ?? [])
            Lockers.Add(process);
        LockStatus = found switch
        {
            null => Loc.T("disk.locks.failed"),
            [] => Loc.T("disk.locks.none", Path.GetFileName(path)),
            _ => Loc.T("disk.locks.found", Path.GetFileName(path)),
        };
    }

    [RelayCommand]
    private async Task EndLockerAsync(LockingProcess process)
    {
        var ended = await Task.Run(() => _files.EndProcess(process));
        if (ended && _lockedPath is { } path)
            await FindLockersAsync(path);
        else if (!ended)
            LockStatus = Loc.T("disk.locks.end_failed", process.Name);
    }

    /// <summary>En büyük dosyalar listesi CSV olarak (yol;bayt).</summary>
    public string LargestFilesCsv() =>
        "Path;Bytes\n" + string.Join("\n", LargestFiles.Select(f => $"\"{f.Path.Replace("\"", "\"\"", StringComparison.Ordinal)}\";{f.Size}"));

    [ObservableProperty]
    public partial string? DuplicateStatus { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task ScanAsync(string path)
    {
        _scan?.Dispose();
        _scan = new CancellationTokenSource();
        IsBusy = true;
        Duplicates.Clear();
        DuplicateStatus = null;
        var started = DateTime.UtcNow;
        try
        {
            var progress = new Progress<ScanProgress>(p =>
                Status = Loc.T("disk.scanning", ByteSize.Count(p.Files), ByteSize.Format(p.Bytes)));
            var root = await DiskScanner.ScanAsync(path, progress, _scan.Token);
            await ShowAsync(root);
            var seconds = (DateTime.UtcNow - started).TotalSeconds;
            Status = Loc.T("disk.scanned", ByteSize.Count(root.FileCount), ByteSize.Format(root.Size), seconds.ToString("N1", ByteSize.Culture));
            Log.Info($"Disk scan of {path}: {root.FileCount} files, {root.Size} bytes in {seconds:N1}s.");
        }
        catch (OperationCanceledException)
        {
            Status = null;
        }
        catch (Exception ex)
        {
            Log.Error($"Disk scan of {path} failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ScanMftAsync(string? drivePath)
    {
        if (_mft is null)
            return;
        var target = string.IsNullOrWhiteSpace(drivePath) ? DefaultNtfsDrive : drivePath;
        if (target.Length == 0)
            return;
        _scan?.Dispose();
        _scan = new CancellationTokenSource();
        IsBusy = true;
        Duplicates.Clear();
        DuplicateStatus = null;
        Status = Loc.T("disk.mft.scanning", target);
        var started = DateTime.UtcNow;
        try
        {
            var root = await _mft.ScanDriveAsync(target[0], _scan.Token);
            if (root is null)
            {
                Status = Loc.T("disk.mft.failed");
                return;
            }
            await ShowAsync(root);
            var seconds = (DateTime.UtcNow - started).TotalSeconds;
            Status = Loc.T("disk.scanned", ByteSize.Count(root.FileCount), ByteSize.Format(root.Size), seconds.ToString("N1", ByteSize.Culture));
            Log.Info($"MFT scan of {target}: {root.FileCount} files, {root.Size} bytes in {seconds:N1}s.");
        }
        catch (OperationCanceledException)
        {
            Status = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Taranmış (ya da dosyadan yüklenmiş) ağacı tüm sekmelere yansıtır.</summary>
    private async Task ShowAsync(DiskNode root)
    {
            Root = root;
            Open(root);
            SearchResults = [];
            BrokenLinks = [];
            var summary = await Task.Run(() => (
                Largest: DiskQueries.LargestFiles(root, 100),
                Extensions: DiskQueries.ByExtension(root),
                Empty: DiskQueries.EmptyFolders(root),
                EmptyFiles: DiskQueries.EmptyFiles(root)));
            LargestFiles = summary.Largest
                .Select(f => new FolderEntry(System.IO.Path.GetFileName(f.Path), f.Path, f.Size, summary.Largest[0].Size, null))
                .ToList();
            var maxExtension = summary.Extensions.FirstOrDefault()?.Bytes ?? 1;
            Extensions = summary.Extensions.Take(60)
                .Select(e => new ExtensionItem(e.Extension.Length == 0 ? Loc.T("disk.ext.none") : e.Extension,
                    ByteSize.Format(e.Bytes), Loc.T("disk.ext.count", ByteSize.Count(e.Count)), (double)e.Bytes / maxExtension))
                .ToList();
            EmptyFolders = summary.Empty.Select(p => new SelectablePath(p, true)).ToList();
            // Boş dosyalar işaret dosyası olabilir (.gitkeep, kilitler): seçili gelmez.
            EmptyFiles = summary.EmptyFiles.Take(2000).Select(p => new SelectablePath(p, false)).ToList();
    }

    public async Task SaveSnapshotAsync(Stream output)
    {
        if (Root is not { } root)
            return;
        IsBusy = true;
        try
        {
            await Task.Run(() => DiskSnapshot.Save(root, output));
            Status = Loc.T("disk.snapshot.saved");
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoadSnapshotAsync(Stream input)
    {
        IsBusy = true;
        try
        {
            var root = await Task.Run(() => DiskSnapshot.Load(input));
            await ShowAsync(root);
            Status = Loc.T("disk.snapshot.loaded", root.FullPath, ByteSize.Count(root.FileCount), ByteSize.Format(root.Size));
        }
        catch (InvalidDataException)
        {
            Status = Loc.T("disk.snapshot.invalid");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- Arama ---

    [ObservableProperty]
    public partial string? SearchText { get; set; }

    [ObservableProperty]
    public partial bool SearchRegex { get; set; }

    [ObservableProperty]
    public partial decimal? SearchMinMb { get; set; }

    public IReadOnlyList<Choice<string>> SearchGroups { get; } =
        [new("", Loc.T("disk.search.anytype")), .. FileTypeGroups.All.Select(g => new Choice<string>(g.Key, Loc.T($"disk.type.{g.Key}")))];

    [ObservableProperty]
    public partial Choice<string>? SearchGroup { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<FolderEntry> SearchResults { get; private set; } = [];

    [ObservableProperty]
    public partial string? SearchStatus { get; private set; }

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (Root is not { } root)
            return;
        var query = new SearchQuery(SearchText, SearchRegex, (long)((SearchMinMb ?? 0) * 1024 * 1024), Group: SearchGroup?.Value);
        try
        {
            var found = await Task.Run(() => DiskSearch.Find(root, query));
            SearchResults = found.Select(f => new FolderEntry(System.IO.Path.GetFileName(f.Path), f.Path, f.Size, found.Count == 0 ? 1 : found[0].Size, null)).ToList();
            SearchStatus = Loc.T("disk.search.found", ByteSize.Count(found.Count), ByteSize.Format(found.Sum(f => f.Size)));
        }
        catch (ArgumentException)
        {
            SearchStatus = Loc.T("disk.search.badregex");
        }
    }

    // --- Kırık kısayollar ---

    [ObservableProperty]
    public partial IReadOnlyList<SelectablePath> BrokenLinks { get; private set; } = [];

    [ObservableProperty]
    public partial string? BrokenStatus { get; private set; }

    /// <summary>Masaüstü ve Başlat menüsü, ayrıca taranmış klasördeki kısayollar.</summary>
    [RelayCommand]
    private async Task FindBrokenLinksAsync()
    {
        var root = Root;
        var found = await Task.Run(() =>
        {
            var folders = new[]
            {
                Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory,
                Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu,
            }.Select(Environment.GetFolderPath).Where(f => f.Length > 0);
            var shortcuts = folders.SelectMany(BrokenShortcuts.ShortcutsIn);
            if (root is not null)
                shortcuts = shortcuts.Concat(DiskQueries.AllFiles(root).Select(f => f.Path).Where(p => p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)));
            return BrokenShortcuts.Find(shortcuts);
        });
        BrokenLinks = found.Select(b => new SelectablePath(b.Path, true)).ToList();
        BrokenStatus = found.Count == 0 ? Loc.T("disk.broken.none") : Loc.T("disk.broken.found", ByteSize.Count(found.Count));
    }

    [RelayCommand]
    private void RecycleBrokenLinks()
    {
        var selected = BrokenLinks.Where(p => p.IsChecked).Select(p => p.Path).ToList();
        if (selected.Count == 0 || !_files.MoveToRecycleBin(selected))
            return;
        BrokenStatus = Loc.T("disk.empty.recycled", ByteSize.Count(selected.Count));
        BrokenLinks = BrokenLinks.Where(p => !p.IsChecked).ToList();
    }

    // --- Güvenli silme ve taşıma ---

    [RelayCommand]
    private async Task ShredAsync(FolderEntry? entry)
    {
        if (entry is null)
            return;
        var count = await Task.Run(() => _files.Shred([entry.Path]));
        Status = Loc.T("disk.shred.done", ByteSize.Count(count), ByteSize.Format(entry.Size));
        Entries = Entries.Where(e => e != entry).ToList();
        LargestFiles = LargestFiles.Where(e => e.Path != entry.Path).ToList();
        SearchResults = SearchResults.Where(e => e.Path != entry.Path).ToList();
    }

    public System.Collections.ObjectModel.ObservableCollection<string> MovedFolders { get; } = new(Services.Settings.MovedFolders);

    public async Task MoveFolderAsync(FolderEntry entry, string targetParent)
    {
        IsBusy = true;
        Status = Loc.T("disk.move.running", entry.Name);
        try
        {
            var guard = new Mop.Platform.Windows.WindowsCleaningPlatform(Services.Settings).Guard;
            var result = await Task.Run(() => Mop.Platform.Windows.FolderMover.Move(entry.Path, targetParent, guard));
            Status = Loc.T($"disk.move.{result}", entry.Name);
            if (result == Mop.Platform.Windows.MoveResult.Moved)
            {
                MovedFolders.Add(entry.Path);
                Services.Settings.MovedFolders = [.. MovedFolders];
                Services.SaveSettings();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task MoveBackAsync(string folder)
    {
        IsBusy = true;
        try
        {
            var result = await Task.Run(() => Mop.Platform.Windows.FolderMover.MoveBack(folder));
            Status = Loc.T(result == Mop.Platform.Windows.MoveResult.Moved ? "disk.move.back" : $"disk.move.{result}", folder);
            if (result is Mop.Platform.Windows.MoveResult.Moved || Mop.Platform.Windows.FolderMover.JunctionTarget(folder) is null)
            {
                MovedFolders.Remove(folder);
                Services.Settings.MovedFolders = [.. MovedFolders];
                Services.SaveSettings();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- Hardlink ve sıkıştırma ---

    /// <summary>İşaretli kopyalar silinmez; her grubun işaretsiz ilk dosyasına hardlink olur.</summary>
    [RelayCommand]
    private void LinkDuplicates()
    {
        var linked = 0;
        var failed = 0;
        foreach (var group in Duplicates)
        {
            if (group.Paths.FirstOrDefault(p => !p.IsChecked) is not { } keep)
                continue;
            foreach (var duplicate in group.Paths.Where(p => p.IsChecked))
            {
                if (_files.ReplaceWithHardLink(keep.Path, duplicate.Path))
                    linked++;
                else
                    failed++;
            }
        }
        DuplicateStatus = Loc.T("disk.dup.linked", ByteSize.Count(linked), ByteSize.Count(failed));
        Duplicates.Clear();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task CompressAsync(string? mode)
    {
        if (Current is not { } folder)
            return;
        IsBusy = true;
        Status = Loc.T("disk.compress.running", folder.FullPath);
        try
        {
            var ok = await _files.CompressFolderAsync(folder.FullPath, mode != "off", _ => { });
            Status = Loc.T(ok ? (mode != "off" ? "disk.compress.done" : "disk.compress.undone") : "disk.compress.failed", folder.FullPath);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelScan() => _scan?.Cancel();

    /// <summary>Bir klasöre girer; liste, baloncuk haritası ve treemap onu gösterir.</summary>
    public void Open(DiskNode node)
    {
        Current = node;
        CurrentFolderTitle = node.Parent is null ? node.FullPath : node.Name;
        var list = node.Directories.Select(d => new FolderEntry(d.Name, d.FullPath, d.Size, node.Size, d))
            .Concat(node.Files.Select(f => new FolderEntry(f.Name, System.IO.Path.Combine(node.FullPath, f.Name), f.Size, node.Size, null)))
            .OrderByDescending(e => e.Size)
            .ToList();
        foreach (var item in list)
            item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(FolderEntry.IsChecked)) RefreshEntrySelection(); };
        Entries = list;
        CurrentFolderMeta = Loc.T("disk.lens.summary", ByteSize.Format(node.Size), ByteSize.Count(list.Count));

        var trail = new List<DiskNode>();
        for (var cur = node; cur is not null; cur = cur.Parent)
            trail.Add(cur);
        trail.Reverse();
        Breadcrumbs = trail.Select((n, idx) => new BreadcrumbNode(n.Parent is null ? n.FullPath.TrimEnd('\\') : n.Name, n, idx == trail.Count - 1)).ToList();
        RefreshEntrySelection();
    }

    public void ToggleEntry(FolderEntry entry) => entry.IsChecked = !entry.IsChecked;

    private void RefreshEntrySelection()
    {
        var chosen = Entries.Where(e => e.IsChecked).ToList();
        HasSelectedEntries = chosen.Count > 0;
        SelectedSummary = chosen.Count > 0
            ? Loc.T("disk.lens.selected", ByteSize.Count(chosen.Count), ByteSize.Format(chosen.Sum(c => c.Size)))
            : null;
        SelectionVersion++;
    }

    [RelayCommand]
    private void SetBubbleView() => IsBubbleView = true;

    [RelayCommand]
    private void SetTreemapView() => IsBubbleView = false;

    [RelayCommand]
    private void ResetScan()
    {
        Root = null;
        Current = null;
        Entries = [];
        Status = null;
    }

    [RelayCommand]
    private void OpenBreadcrumb(BreadcrumbNode crumb) => Open(crumb.Node);

    [RelayCommand]
    private void RecycleSelectedEntries()
    {
        var chosen = Entries.Where(e => e.IsChecked).ToList();
        if (chosen.Count == 0 || !_files.MoveToRecycleBin(chosen.Select(c => c.Path).ToList()))
            return;
        Status = Loc.T("disk.recycled", ByteSize.Format(chosen.Sum(c => c.Size)));
        var removed = chosen.Select(c => c.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Entries = Entries.Where(e => !removed.Contains(e.Path)).ToList();
        LargestFiles = LargestFiles.Where(e => !removed.Contains(e.Path)).ToList();
        RefreshEntrySelection();
    }

    [RelayCommand]
    private void OpenEntry(FolderEntry? entry)
    {
        if (entry?.Directory is { } directory)
            Open(directory);
    }

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void GoUp()
    {
        if (Current?.Parent is { } parent)
            Open(parent);
    }

    [RelayCommand]
    private void Reveal(FolderEntry? entry)
    {
        if (entry is not null)
            _files.Reveal(entry.Path);
    }

    [RelayCommand]
    private void RevealPath(string? path)
    {
        if (path is not null)
            _files.Reveal(path);
    }

    [RelayCommand]
    private void Recycle(FolderEntry? entry)
    {
        if (entry is null || !_files.MoveToRecycleBin([entry.Path]))
            return;
        Status = Loc.T("disk.recycled", ByteSize.Format(entry.Size));
        Entries = Entries.Where(e => e != entry).ToList();
        LargestFiles = LargestFiles.Where(e => e.Path != entry.Path).ToList();
        SearchResults = SearchResults.Where(e => e.Path != entry.Path).ToList();
        RefreshEntrySelection();
    }

    [RelayCommand]
    private void RecyclePath((string Path, long Size) target)
    {
        if (string.IsNullOrWhiteSpace(target.Path) || !_files.MoveToRecycleBin([target.Path]))
            return;
        Status = Loc.T("disk.recycled", ByteSize.Format(target.Size));
        Entries = Entries.Where(e => !e.Path.Equals(target.Path, StringComparison.OrdinalIgnoreCase)).ToList();
        LargestFiles = LargestFiles.Where(e => !e.Path.Equals(target.Path, StringComparison.OrdinalIgnoreCase)).ToList();
        SearchResults = SearchResults.Where(e => !e.Path.Equals(target.Path, StringComparison.OrdinalIgnoreCase)).ToList();
        RefreshEntrySelection();
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task FindDuplicatesAsync()
    {
        // Açık olan klasörde aranır: tüm sürücüyü hash'lemek saatler sürebilir.
        if ((Current ?? Root) is not { } root)
            return;
        IsBusy = true;
        Duplicates.Clear();
        try
        {
            var progress = new Progress<double>(p => DuplicateStatus = Loc.T("disk.dup.searching", (p * 100).ToString("N0", ByteSize.Culture)));
            var groups = await Task.Run(() => DuplicateFinder.FindAsync(DiskQueries.AllFiles(root), DuplicateMinimum, progress));
            foreach (var group in groups.Take(500))
                Duplicates.Add(new DuplicateGroupItem(group));
            DuplicateStatus = groups.Count == 0
                ? Loc.T("disk.dup.none")
                : Loc.T("disk.dup.found", ByteSize.Count(groups.Count), ByteSize.Format(groups.Sum(g => g.Wasted)));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RecycleDuplicates()
    {
        var selected = Duplicates.SelectMany(g => g.Paths).Where(p => p.IsChecked).Select(p => p.Path).ToList();
        if (selected.Count == 0 || !_files.MoveToRecycleBin(selected))
            return;
        DuplicateStatus = Loc.T("disk.dup.recycled", ByteSize.Count(selected.Count));
        Duplicates.Clear();
    }

    [RelayCommand]
    private void RecycleEmptyFolders()
    {
        var selected = EmptyFolders.Concat(EmptyFiles).Where(p => p.IsChecked).Select(p => p.Path).ToList();
        if (selected.Count == 0 || !_files.MoveToRecycleBin(selected))
            return;
        Status = Loc.T("disk.empty.recycled", ByteSize.Count(selected.Count));
        EmptyFolders = EmptyFolders.Where(p => !p.IsChecked).ToList();
        EmptyFiles = EmptyFiles.Where(p => !p.IsChecked).ToList();
    }

    // --- Dosya sağlığı (bozuk dosya, yanlış uzantı, sorunlu ad, EXIF) ---

    public ObservableCollection<FileHealthRow> HealthIssues { get; } = [];

    [ObservableProperty]
    public partial string? HealthStatus { get; private set; }

    [ObservableProperty]
    public partial bool HasExifIssues { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task AnalyzeHealthAsync()
    {
        if ((Current ?? Root) is not { } root)
            return;
        IsBusy = true;
        HealthIssues.Clear();
        HasExifIssues = false;
        HealthStatus = Loc.T("disk.health.scanning");
        try
        {
            var issues = await Task.Run(() => FileHealthAnalyzer.AnalyzeTree(root));
            foreach (var issue in issues)
                HealthIssues.Add(new FileHealthRow(issue));
            HasExifIssues = issues.Any(i => i.Kind == FileIssueKind.HasExif);
            HealthStatus = issues.Count == 0
                ? Loc.T("disk.health.none")
                : Loc.T("disk.health.found", ByteSize.Count(issues.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void StripOneExif(FileHealthRow row)
    {
        if (!row.CanStripExif)
            return;
        if (ExifStripper.StripFileInPlace(row.Path))
        {
            HealthIssues.Remove(row);
            HasExifIssues = HealthIssues.Any(i => i.CanStripExif);
            HealthStatus = Loc.T("disk.health.stripped", "1");
        }
    }

    [RelayCommand]
    private async Task StripAllExifAsync()
    {
        var targets = HealthIssues.Where(i => i.CanStripExif).ToList();
        if (targets.Count == 0)
            return;
        IsBusy = true;
        try
        {
            var stripped = await Task.Run(() => targets.Where(t => ExifStripper.StripFileInPlace(t.Path)).ToList());
            foreach (var item in stripped)
                HealthIssues.Remove(item);
            HasExifIssues = HealthIssues.Any(i => i.CanStripExif);
            HealthStatus = Loc.T("disk.health.stripped", ByteSize.Count(stripped.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    // --- Benzer resim / video ve aynı müzik ---

    public ObservableCollection<SimilarMediaGroupItem> SimilarMedia { get; } = [];

    [ObservableProperty]
    public partial string? SimilarStatus { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task FindSimilarImagesAsync()
    {
        if ((Current ?? Root) is not { } root)
            return;
        IsBusy = true;
        SimilarMedia.Clear();
        SimilarStatus = Loc.T("disk.similar.searching");
        try
        {
            var groups = await Task.Run(() => SimilarMediaFinder.FindSimilarImages(root, LoadGrayscale9x8));
            foreach (var g in groups.Take(300))
                SimilarMedia.Add(new SimilarMediaGroupItem(g));
            SimilarStatus = groups.Count == 0
                ? Loc.T("disk.similar.none")
                : Loc.T("disk.similar.found", ByteSize.Count(groups.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task FindDuplicateMusicAsync()
    {
        if ((Current ?? Root) is not { } root)
            return;
        IsBusy = true;
        SimilarMedia.Clear();
        SimilarStatus = Loc.T("disk.similar.searching");
        try
        {
            IReadOnlyList<SimilarMediaGroup>? groups = null;
            if (SimilarMediaFinder.FindCzkawkaCli() is { } czkawka)
                groups = await SimilarMediaFinder.RunCzkawkaAsync(czkawka, "music", root.FullPath);
            groups ??= await Task.Run(() => SimilarMediaFinder.FindDuplicateMusicBuiltIn(root));
            foreach (var g in groups.Take(300))
                SimilarMedia.Add(new SimilarMediaGroupItem(g));
            SimilarStatus = groups.Count == 0
                ? Loc.T("disk.similar.none")
                : Loc.T("disk.similar.found", ByteSize.Count(groups.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task FindSimilarVideosAsync()
    {
        if ((Current ?? Root) is not { } root)
            return;
        if (SimilarMediaFinder.FindCzkawkaCli() is not { } czkawka)
        {
            SimilarStatus = Loc.T("disk.similar.noczkawka");
            return;
        }
        IsBusy = true;
        SimilarMedia.Clear();
        SimilarStatus = Loc.T("disk.similar.searching");
        try
        {
            var groups = await SimilarMediaFinder.RunCzkawkaAsync(czkawka, "video", root.FullPath) ?? [];
            foreach (var g in groups.Take(300))
                SimilarMedia.Add(new SimilarMediaGroupItem(g));
            SimilarStatus = groups.Count == 0
                ? Loc.T("disk.similar.none")
                : Loc.T("disk.similar.found", ByteSize.Count(groups.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RecycleSimilarMedia()
    {
        var selected = SimilarMedia.SelectMany(g => g.Paths).Where(p => p.IsChecked).Select(p => p.Path).ToList();
        if (selected.Count == 0 || !_files.MoveToRecycleBin(selected))
            return;
        SimilarStatus = Loc.T("disk.dup.recycled", ByteSize.Count(selected.Count));
        SimilarMedia.Clear();
    }

    private static byte[]? LoadGrayscale9x8(string path)
    {
        try
        {
            using var bitmap = SkiaSharp.SKBitmap.Decode(path);
            if (bitmap is null || bitmap.Width == 0 || bitmap.Height == 0)
                return null;
            var info = new SkiaSharp.SKImageInfo(PerceptualHash.GridWidth, PerceptualHash.GridHeight, SkiaSharp.SKColorType.Gray8);
            using var resized = bitmap.Resize(info, SkiaSharp.SKSamplingOptions.Default);
            if (resized is null)
                return null;
            var bytes = resized.Bytes;
            return bytes.Length >= 72 ? bytes : null;
        }
        catch
        {
            return null;
        }
    }

    // --- Silinmiş dosya kurtarma (MFT salt okunur) ---

    public ObservableCollection<DeletedFileRow> DeletedFiles { get; } = [];

    [ObservableProperty]
    public partial string? RecoveryStatus { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ScanDeletedFilesAsync()
    {
        if (_recovery is null)
            return;
        var drivePath = Root?.FullPath ?? DefaultNtfsDrive;
        if (string.IsNullOrEmpty(drivePath))
            return;
        var driveLetter = char.ToUpperInvariant(drivePath[0]);
        IsBusy = true;
        DeletedFiles.Clear();
        RecoveryStatus = Loc.T("disk.recovery.scanning");
        try
        {
            var found = await _recovery.ScanDeletedAsync(driveLetter);
            if (found is null)
            {
                RecoveryStatus = Loc.T("disk.recovery.failed");
                return;
            }
            foreach (var entry in found)
                DeletedFiles.Add(new DeletedFileRow(entry, driveLetter));
            RecoveryStatus = found.Count == 0
                ? Loc.T("disk.recovery.none")
                : Loc.T("disk.recovery.found", ByteSize.Count(found.Count));
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RecoverDeletedFileAsync(DeletedFileRow row, string destinationPath)
    {
        if (_recovery is null)
            return;
        if (!DeletedFileRecovery.IsValidDestination(row.DriveLetter, destinationPath))
        {
            RecoveryStatus = Loc.T("disk.recovery.samedrive", row.DriveLetter);
            return;
        }
        IsBusy = true;
        try
        {
            var ok = await _recovery.RecoverAsync(row.DriveLetter, row.Entry.RecordNumber, destinationPath);
            RecoveryStatus = ok ? Loc.T("disk.recovery.ok", row.Name) : Loc.T("disk.recovery.err", row.Name);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
