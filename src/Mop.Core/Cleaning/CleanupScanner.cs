using System.Text.RegularExpressions;

namespace Mop.Core.Cleaning;

public sealed record FileTarget(string Path, long Size, bool IsDirectory);

public sealed record RegistryTarget(string Key, string? ValueName);

/// <summary>Bir ayar dosyasından tek kaydın silinmesi (json/ini).</summary>
public sealed record EditTarget(string Path, string Command, string? Address, string? Section, string? Parameter);

/// <summary>Bir veritabanının içinden kayıt silme ya da küçültme (bkz. <see cref="BrowserDatabases"/>).</summary>
public sealed record DatabaseTarget(string Path, string Command, long Rows, long Bytes);

/// <summary>Bir seçeneğin analiz sonucu: silinecek her şey ve toplam boyut.</summary>
public sealed class OptionScanResult(CleanerDefinition cleaner, CleanerOption option)
{
    public CleanerDefinition Cleaner { get; } = cleaner;
    public CleanerOption Option { get; } = option;
    public List<FileTarget> Files { get; } = [];
    public List<RegistryTarget> Registry { get; } = [];
    public List<EditTarget> Edits { get; } = [];
    public List<DatabaseTarget> Databases { get; } = [];
    public List<string> Specials { get; } = [];
    public long SpecialBytes { get; set; }
    public long SpecialItems { get; set; }

    /// <summary>Bazı klasörler okunamadı; gerçek boyut daha büyük olabilir (genelde yönetici yetkisi gerekir).</summary>
    public bool AccessDenied { get; set; }

    public long Bytes => Files.Sum(f => f.Size) + Databases.Sum(d => d.Bytes) + SpecialBytes;

    public long ItemCount => Files.Count(f => !f.IsDirectory) + Registry.Count + Edits.Count + Databases.Sum(d => d.Rows) + SpecialItems;
}

/// <summary>Bir seçeneğin neyi sileceğini bulur; hiçbir şeyi değiştirmez.</summary>
public sealed class CleanupScanner(ICleaningPlatform platform)
{
    private readonly StringComparer _comparer = platform.CaseInsensitivePaths ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private readonly RegexOptions _regexOptions = platform.CaseInsensitivePaths
        ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        : RegexOptions.CultureInvariant;

    public OptionScanResult Scan(CleanerDefinition cleaner, CleanerOption option, CancellationToken cancellationToken = default)
    {
        var result = new OptionScanResult(cleaner, option);
        var seen = new HashSet<string>(_comparer);

        foreach (var action in option.Actions)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (action.Command)
            {
                case "delete":
                    ScanDelete(action, result, seen, cancellationToken);
                    break;
                case "json":
                case "ini":
                    ScanEdits(action, result);
                    break;
                case var db when BrowserDatabases.Commands.Contains(db):
                    ScanDatabases(action, result);
                    break;
                case "winreg":
                    foreach (var key in action.Paths)
                    {
                        if (platform.RegistryExists(key, action.Name))
                            result.Registry.Add(new RegistryTarget(key, action.Name));
                    }
                    break;
                default:
                    if (platform.ScanSpecial(action.Command) is { } special && special.Items > 0)
                    {
                        result.Specials.Add(action.Command);
                        result.SpecialBytes += special.Bytes;
                        result.SpecialItems += special.Items;
                    }
                    break;
            }
        }
        return result;
    }

    /// <summary>Uygulama bu bilgisayarda var mı: yollarından en az biri gerçekten mevcut mu.</summary>
    public bool IsDetected(CleanerDefinition cleaner) =>
        cleaner.Options.SelectMany(o => o.Actions)
            .Where(a => a.Command is "delete" or "json" or "ini" || BrowserDatabases.Commands.Contains(a.Command))
            .SelectMany(a => a.Paths)
            .SelectMany(platform.Expander.Expand)
            .Where(Path.IsPathFullyQualified)
            .Any(p => Glob.Expand(p, platform.CaseInsensitivePaths).Any());

    private void ScanEdits(CleanerAction action, OptionScanResult result)
    {
        foreach (var file in action.Paths.SelectMany(platform.Expander.Expand).SelectMany(p => Glob.Expand(p, platform.CaseInsensitivePaths)))
        {
            if (!File.Exists(file) || !platform.Guard.CanDelete(file))
                continue;
            var found = action.Command == "json"
                ? action.Address is { } address && ConfigFileEditor.JsonHas(file, address)
                : action.Section is { } section && ConfigFileEditor.IniHas(file, section, action.Parameter);
            if (found)
                result.Edits.Add(new EditTarget(file, action.Command, action.Address, action.Section, action.Parameter));
        }
    }

    private void ScanDatabases(CleanerAction action, OptionScanResult result)
    {
        foreach (var file in action.Paths.SelectMany(platform.Expander.Expand).SelectMany(p => Glob.Expand(p, platform.CaseInsensitivePaths)))
        {
            if (!File.Exists(file) || !platform.Guard.CanDelete(file))
                continue;
            var (rows, bytes) = BrowserDatabases.Preview(action.Command, file, platform.Guard.KeepCookies);
            if (rows > 0 && (bytes > 0 || action.Command != "sqlite.vacuum"))
                result.Databases.Add(new DatabaseTarget(file, action.Command, action.Command == "sqlite.vacuum" ? 0 : rows, bytes));
        }
    }

    private void ScanDelete(CleanerAction action, OptionScanResult result, HashSet<string> seen, CancellationToken ct)
    {
        var filter = new Filter(action, _regexOptions);
        foreach (var match in action.Paths.SelectMany(platform.Expander.Expand).SelectMany(p => Glob.Expand(p, platform.CaseInsensitivePaths)))
        {
            ct.ThrowIfCancellationRequested();
            switch (action.Search)
            {
                case "file":
                case "glob":
                    AddExisting(match, filter, result, seen);
                    break;
                case "walk.files":
                    Walk(match, includeDirectories: false, filter, result, seen, ct);
                    break;
                case "walk.all":
                    Walk(match, includeDirectories: true, filter, result, seen, ct);
                    break;
                case "walk.top":
                    Walk(match, includeDirectories: true, filter, result, seen, ct);
                    if (Directory.Exists(match))
                        Add(new FileTarget(match, 0, IsDirectory: true), filter, result, seen);
                    break;
            }
        }
    }

    private void AddExisting(string path, Filter filter, OptionScanResult result, HashSet<string> seen)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Exists)
                Add(new FileTarget(path, info.Length, false), filter, result, seen, info.LastWriteTimeUtc);
            else if (Directory.Exists(path))
                Add(new FileTarget(path, 0, true), filter, result, seen);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            result.AccessDenied = true;
        }
    }

    /// <summary>Klasörün altını gezer; bağlantılara (junction/symlink) girmez ve onları silmez.</summary>
    private void Walk(string root, bool includeDirectories, Filter filter, OptionScanResult result, HashSet<string> seen, CancellationToken ct)
    {
        if (!Directory.Exists(root))
            return;

        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var directory = pending.Pop();
            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = new DirectoryInfo(directory).EnumerateFileSystemInfos("*", WalkOptions).ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                result.AccessDenied = true;
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    continue;
                if (entry is DirectoryInfo)
                {
                    pending.Push(entry.FullName);
                    if (includeDirectories)
                        Add(new FileTarget(entry.FullName, 0, true), filter, result, seen);
                }
                else if (entry is FileInfo file)
                {
                    Add(new FileTarget(file.FullName, file.Length, false), filter, result, seen, file.LastWriteTimeUtc);
                }
            }
        }
    }

    private void Add(FileTarget target, Filter filter, OptionScanResult result, HashSet<string> seen, DateTime? lastWriteUtc = null)
    {
        if (!filter.Accepts(target, lastWriteUtc))
            return;
        if (!platform.Guard.CanDelete(target.Path))
            return;
        if (seen.Add(target.Path))
            result.Files.Add(target);
    }

    // Klasör okunamazsa hatayı yakalamak için IgnoreInaccessible kapalı.
    private static readonly EnumerationOptions WalkOptions = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
        MatchType = MatchType.Simple,
    };

    private sealed class Filter
    {
        private readonly Regex? _regex;
        private readonly Regex? _nregex;
        private readonly Regex? _wholeRegex;
        private readonly Regex? _nwholeRegex;
        private readonly string? _type;
        private readonly DateTime? _olderThanUtc;

        public Filter(CleanerAction action, RegexOptions options)
        {
            _regex = Compile(action.Regex, options);
            _nregex = Compile(action.NRegex, options);
            _wholeRegex = Compile(action.WholeRegex, options);
            _nwholeRegex = Compile(action.NWholeRegex, options);
            _type = action.Type;
            _olderThanUtc = action.OlderThanDays is { } days ? DateTime.UtcNow.AddDays(-days) : null;
        }

        public bool Accepts(FileTarget target, DateTime? lastWriteUtc)
        {
            if (_type == "f" && target.IsDirectory)
                return false;
            if (_type == "d" && !target.IsDirectory)
                return false;
            var name = Path.GetFileName(target.Path);
            if (_regex is not null && !_regex.IsMatch(name))
                return false;
            if (_nregex is not null && _nregex.IsMatch(name))
                return false;
            if (_wholeRegex is not null && !_wholeRegex.IsMatch(target.Path))
                return false;
            if (_nwholeRegex is not null && _nwholeRegex.IsMatch(target.Path))
                return false;
            if (_olderThanUtc is { } limit && !target.IsDirectory && lastWriteUtc is { } written && written > limit)
                return false;
            return true;
        }

        private static Regex? Compile(string? pattern, RegexOptions options) =>
            string.IsNullOrEmpty(pattern) ? null : new Regex(pattern, options);
    }
}
