namespace Mop.Core.Diagnostics;

public enum CrashKind
{
    /// <summary>Mavi ekran (BugCheck).</summary>
    BlueScreen,

    /// <summary>Elektrik kesilmesi ya da donma sonrası zorla kapatma (Kernel-Power 41, kod 0).</summary>
    UnexpectedShutdown,
}

public sealed record CrashEvent(DateTime Time, CrashKind Kind, string? Code);

public sealed record AppCrash(string App, int Count, DateTime Last, string? Module);

public sealed record CrashHistory(IReadOnlyList<CrashEvent> SystemCrashes, IReadOnlyList<AppCrash> AppCrashes);

public interface ICrashHistory
{
    Task<CrashHistory?> ReadAsync(int days, CancellationToken cancellationToken = default);
}

/// <summary>Sık görülen mavi ekran kodlarının sade açıklaması için anahtar ("bugcheck.0x124" gibi).</summary>
public static class BugCheck
{
    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "0x0A", "0x1A", "0x1E", "0x3B", "0x50", "0x7A", "0x7E", "0x9F", "0xA0", "0xC2", "0xD1", "0xEF", "0xF4",
        "0x116", "0x117", "0x124", "0x133", "0x139", "0x154", "0x1E0",
    };

    /// <summary>"0x0000009f" ya da "159" → "0x9F".</summary>
    public static string? Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;
        var text = code.Trim().Split([' ', '('], 2)[0];
        ulong value;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (!ulong.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value))
                return null;
        }
        else if (!ulong.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out value))
        {
            return null;
        }
        // Kod 0 "hata kodu yok" demektir; tek haneli kodlar iki haneye tamamlanır (0xA → 0x0A).
        return value == 0 ? null : "0x" + value.ToString("X", System.Globalization.CultureInfo.InvariantCulture).PadLeft(2, '0');
    }

    public static string ExplanationKey(string? normalized) =>
        normalized is not null && Known.Contains(normalized) ? $"bugcheck.0x{normalized[2..].ToUpperInvariant()}" : "bugcheck.other";
}
