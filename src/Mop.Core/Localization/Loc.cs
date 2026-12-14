using System.Globalization;
using System.Text.Json;

namespace Mop.Core.Localization;

/// <summary>
/// Arayüz metinleri. Her dil Strings/&lt;kod&gt;.json dosyasında anahtar → metin olarak durur.
/// Bulunamayan anahtar önce İngilizceye, o da yoksa anahtarın kendisine düşer.
/// </summary>
public static class Loc
{
    public const string Fallback = "en";

    public static IReadOnlyList<string> Supported { get; } = ["tr", "en"];

    private static readonly Dictionary<string, Dictionary<string, string>> Cache = new();
    private static Dictionary<string, string> _current = Load(Fallback);

    public static string Language { get; private set; } = Fallback;

    /// <summary>Kayıtlı bir tercih yoksa sistem diline göre seçer (Türkçe sistemde tr, diğerlerinde en).</summary>
    public static string Resolve(string? preferred) =>
        preferred is not null && Supported.Contains(preferred)
            ? preferred
            : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : Fallback;

    public static void SetLanguage(string language)
    {
        Language = Supported.Contains(language) ? language : Fallback;
        _current = Load(Language);
    }

    public static string T(string key) =>
        _current.TryGetValue(key, out var text) || Load(Fallback).TryGetValue(key, out text) ? text : key;

    public static string T(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, T(key), args);

    /// <summary>Anahtarın bu dilde (ya da İngilizcede) karşılığı varsa döndürür; yoksa null.</summary>
    public static string? TryT(string key) =>
        _current.TryGetValue(key, out var text) || Load(Fallback).TryGetValue(key, out text) ? text : null;

    /// <summary>Bir dildeki tüm anahtarlar (testler için).</summary>
    public static IReadOnlyCollection<string> Keys(string language) => Load(language).Keys;

    private static Dictionary<string, string> Load(string language)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(language, out var cached))
                return cached;

            using var stream = typeof(Loc).Assembly.GetManifestResourceStream($"Mop.Strings.{language}.json")
                ?? throw new InvalidOperationException($"Language file not found: {language}");
            var map = JsonSerializer.Deserialize(stream, LocJsonContext.Default.DictionaryStringString)
                ?? throw new InvalidOperationException($"Language file is empty: {language}");
            Cache[language] = map;
            return map;
        }
    }
}
