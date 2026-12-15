using System.Text.RegularExpressions;

namespace Mop.Core.Programs;

public enum SearchMatchMode
{
    Any,
    Contains,
    Exact,
    Regex,
}

public enum SearchTargetProperty
{
    All,
    Name,
    Publisher,
    Version,
    UninstallCommand,
    Source,
}

public enum ProgramSortColumn
{
    Name,
    Publisher,
    Certificate,
    Version,
    InstallDate,
    Size,
    Startup,
    Architecture,
}

public enum SizeGroupBucket
{
    Gigabytes,
    Megabytes,
    Kilobytes,
    Unknown,
}

public sealed record ProgramFilterOptions
{
    public string? Query { get; init; }
    public SearchMatchMode MatchMode { get; init; } = SearchMatchMode.Any;
    public SearchTargetProperty TargetProperty { get; init; } = SearchTargetProperty.All;
    public bool InvertResults { get; init; }

    public bool HideMicrosoft { get; init; }
    public bool ShowUnregistered { get; init; } = true;
    public bool ShowSystemComponents { get; init; }
    public bool ShowProtected { get; init; } = true;
    public bool ShowUpdates { get; init; }
    public bool ShowStoreApps { get; init; } = true;
    public bool ShowSteamGames { get; init; } = true;
    public bool ShowPackageManagers { get; init; } = true;
    public bool OnlyBloatware { get; init; }

    public ProgramSortColumn SortColumn { get; init; } = ProgramSortColumn.Size;
    public bool SortDescending { get; init; } = true;
}

/// <summary>BCU tarzı program filtreleme, arama, gruplama ve sıralama motoru.</summary>
public static class ProgramFilterEngine
{
    public static IReadOnlyList<InstalledApp> FilterAndSort(IEnumerable<InstalledApp> apps, ProgramFilterOptions options)
    {
        var filtered = apps.Where(a => PassesCategoryFilters(a, options))
            .Where(a => MatchesSearch(a, options));

        return Sort(filtered, options.SortColumn, options.SortDescending).ToList();
    }

    public static SizeGroupBucket BucketOf(long? sizeBytes) => sizeBytes switch
    {
        null or <= 0 => SizeGroupBucket.Unknown,
        >= 1024L * 1024 * 1024 => SizeGroupBucket.Gigabytes,
        >= 1024L * 1024 => SizeGroupBucket.Megabytes,
        _ => SizeGroupBucket.Kilobytes,
    };

    private static bool PassesCategoryFilters(InstalledApp app, ProgramFilterOptions o)
    {
        if (o.HideMicrosoft && IsMicrosoftPublisher(app.Publisher))
            return false;
        if (!o.ShowUnregistered && app.IsUnregistered)
            return false;
        if (!o.ShowSystemComponents && app.IsSystemComponent)
            return false;
        if (!o.ShowProtected && app.IsProtected)
            return false;
        if (!o.ShowUpdates && app.IsUpdate)
            return false;
        if (!o.ShowStoreApps && app.Source == AppSource.Store)
            return false;
        if (!o.ShowSteamGames && app.Source == AppSource.Steam)
            return false;
        if (!o.ShowPackageManagers && app.Source is AppSource.Scoop or AppSource.Chocolatey or AppSource.Pip or AppSource.Npm)
            return false;
        if (o.OnlyBloatware && app.Bloat == BloatRating.None)
            return false;
        return true;
    }

    private static bool IsMicrosoftPublisher(string? publisher) =>
        !string.IsNullOrWhiteSpace(publisher) && publisher.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);

    private static bool MatchesSearch(InstalledApp app, ProgramFilterOptions o)
    {
        var query = o.Query?.Trim();
        if (string.IsNullOrEmpty(query))
            return true;

        var fields = o.TargetProperty switch
        {
            SearchTargetProperty.Name => new[] { app.Name },
            SearchTargetProperty.Publisher => [app.Publisher ?? ""],
            SearchTargetProperty.Version => [app.Version ?? ""],
            SearchTargetProperty.UninstallCommand => [app.UninstallCommand ?? ""],
            SearchTargetProperty.Source => [app.Source.ToString()],
            _ => [app.Name, app.Publisher ?? "", app.Version ?? "", app.UninstallCommand ?? "", app.InstallLocation ?? "", app.Source.ToString()],
        };

        bool matched;
        switch (o.MatchMode)
        {
            case SearchMatchMode.Exact:
                matched = fields.Any(f => f.Equals(query, StringComparison.CurrentCultureIgnoreCase));
                break;
            case SearchMatchMode.Regex:
                try
                {
                    var rx = new Regex(query, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(150));
                    matched = fields.Any(f => rx.IsMatch(f));
                }
                catch (ArgumentException)
                {
                    matched = false;
                }
                break;
            case SearchMatchMode.Contains:
                matched = fields.Any(f => f.Contains(query, StringComparison.CurrentCultureIgnoreCase));
                break;
            default: // Any: boşlukla ayrılmış kelimelerin herhangi biri
                var terms = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                matched = terms.Any(t => fields.Any(f => f.Contains(t, StringComparison.CurrentCultureIgnoreCase)));
                break;
        }

        return o.InvertResults ? !matched : matched;
    }

    private static IEnumerable<InstalledApp> Sort(IEnumerable<InstalledApp> items, ProgramSortColumn column, bool descending)
    {
        return (column, descending) switch
        {
            (ProgramSortColumn.Publisher, false) => items.OrderBy(a => a.Publisher ?? "", StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Publisher, true) => items.OrderByDescending(a => a.Publisher ?? "", StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Certificate, false) => items.OrderBy(a => a.Certificate).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Certificate, true) => items.OrderByDescending(a => a.Certificate).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Version, false) => items.OrderBy(a => a.Version ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Version, true) => items.OrderByDescending(a => a.Version ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.InstallDate, false) => items.OrderBy(a => a.InstallDate ?? DateOnly.MinValue).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.InstallDate, true) => items.OrderByDescending(a => a.InstallDate ?? DateOnly.MinValue).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Size, false) => items.OrderBy(a => a.SizeBytes ?? -1).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Size, true) => items.OrderByDescending(a => a.SizeBytes ?? -1).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Startup, false) => items.OrderBy(a => a.RunsAtStartup).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Startup, true) => items.OrderByDescending(a => a.RunsAtStartup).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Architecture, false) => items.OrderBy(a => a.Architecture ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (ProgramSortColumn.Architecture, true) => items.OrderByDescending(a => a.Architecture ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            (_, true) => items.OrderByDescending(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
            _ => items.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase),
        };
    }
}
