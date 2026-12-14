namespace Mop.Core.Cleaning;

public enum CleanerCategory
{
    System,
    Browser,
    Application,
    Developer,
}

public enum CleanerRisk
{
    /// <summary>Sadece önbellek ve geçici veri; varsayılan olarak seçili gelir.</summary>
    Safe,

    /// <summary>Kullanıcı verisi (geçmiş, çerez, oturum) veya yeniden indirme gerektirir; kullanıcı kendisi seçer.</summary>
    Caution,
}

/// <summary>
/// CleanerML'deki tek bir &lt;action&gt;. Paths, $$değişken$$ açılımından sonra gelen ham yollardır;
/// ortam değişkenleri ve glob tarama sırasında açılır.
/// </summary>
public sealed record CleanerAction(
    string Command,
    string Search,
    IReadOnlyList<string> Paths,
    string? Name = null,
    string? Regex = null,
    string? NRegex = null,
    string? WholeRegex = null,
    string? NWholeRegex = null,
    string? Type = null,
    int? OlderThanDays = null,
    string? Address = null,
    string? Section = null,
    string? Parameter = null);

public sealed class CleanerOption
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public string? Description { get; init; }
    public string? Warning { get; init; }
    public required IReadOnlyList<CleanerAction> Actions { get; init; }
    public CleanerRisk Risk { get; init; }

    /// <summary>Sistem klasörlerine veya HKLM'ye dokunur; temizlik yetkili süreçte yapılır.</summary>
    public bool RequiresAdmin { get; set; }

    /// <summary>"cleaner/option" biçiminde, yetkili sürece gönderilen sabit kimlik.</summary>
    public string Key { get; set; } = "";
}

public sealed class CleanerDefinition
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public string? Description { get; init; }
    public CleanerCategory Category { get; set; }

    /// <summary>Açıkken dosyalarını kilitleyen süreçler (ör. chrome.exe).</summary>
    public IReadOnlyList<string> RunningProcesses { get; init; } = [];

    public required IReadOnlyList<CleanerOption> Options { get; init; }
}
