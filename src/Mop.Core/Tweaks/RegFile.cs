using System.Globalization;
using System.Text;

namespace Mop.Core.Tweaks;

public enum RegValueKind
{
    DWord,
    String,
    Binary,
    ExpandString,
    QWord,
    MultiString,
}

/// <summary>
/// Registry'de tutulan bir değer. Veri: DWord → int, QWord → long, String/ExpandString → string,
/// Binary → byte[], MultiString → string[].
/// </summary>
public sealed record RegValue(RegValueKind Kind, object Data)
{
    public bool SameAs(RegValue? other) => other is not null && other.Kind == Kind && Kind switch
    {
        RegValueKind.Binary => ((byte[])Data).AsSpan().SequenceEqual((byte[])other.Data),
        RegValueKind.MultiString => ((string[])Data).SequenceEqual((string[])other.Data),
        _ => Equals(Data, other.Data),
    };
}

public enum RegOperationKind
{
    SetValue,
    DeleteValue,
    DeleteKey,
}

/// <param name="Key">Kısa kökle: HKCU\..., HKLM\...</param>
/// <param name="Name">Değer adı; "" varsayılan değerdir, anahtar işlemlerinde null.</param>
public sealed record RegOperation(RegOperationKind Kind, string Key, string? Name = null, RegValue? Value = null);

/// <summary>
/// Windows Kayıt Defteri Düzenleyicisi'nin .reg biçimini okur (Win11Debloat ayarları bu biçimde).
/// Desteklenen: anahtar, [-anahtar silme], "ad"=dword:, "ad"="metin", "ad"=hex:, "ad"=- (değer silme), @ varsayılan değer.
/// </summary>
public static class RegFile
{
    public static IReadOnlyList<RegOperation> Parse(string text)
    {
        var operations = new List<RegOperation>();
        string? key = null;
        foreach (var raw in JoinContinuations(text))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith("Windows Registry Editor", StringComparison.Ordinal) || line == "REGEDIT4")
                continue;

            if (line.StartsWith("[-", StringComparison.Ordinal) && line.EndsWith(']'))
            {
                operations.Add(new RegOperation(RegOperationKind.DeleteKey, ShortKey(line[2..^1])));
                key = null;
                continue;
            }
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                key = ShortKey(line[1..^1]);
                continue;
            }
            if (key is null)
                throw new FormatException($"Value outside of a key: {line}");

            var (name, valueText) = SplitNameValue(line);
            if (valueText == "-")
                operations.Add(new RegOperation(RegOperationKind.DeleteValue, key, name));
            else
                operations.Add(new RegOperation(RegOperationKind.SetValue, key, name, ParseValue(valueText)));
        }
        return operations;
    }

    /// <summary>HKEY_CURRENT_USER\x → HKCU\x</summary>
    public static string ShortKey(string key)
    {
        foreach (var (longName, shortName) in Hives)
        {
            if (key.StartsWith(longName + "\\", StringComparison.OrdinalIgnoreCase) || key.Equals(longName, StringComparison.OrdinalIgnoreCase))
                return shortName + key[longName.Length..];
        }
        return key;
    }

    private static readonly (string Long, string Short)[] Hives =
    [
        ("HKEY_CURRENT_USER", "HKCU"), ("HKEY_LOCAL_MACHINE", "HKLM"), ("HKEY_CLASSES_ROOT", "HKCR"), ("HKEY_USERS", "HKU"),
    ];

    /// <summary>Satır sonundaki "\" ile bölünmüş hex değerlerini birleştirir.</summary>
    private static IEnumerable<string> JoinContinuations(string text)
    {
        var buffer = new StringBuilder();
        foreach (var line in text.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            var trimmed = line.TrimEnd();
            if (trimmed.EndsWith('\\') && !trimmed.TrimStart().StartsWith('['))
            {
                buffer.Append(trimmed[..^1].Trim());
                continue;
            }
            buffer.Append(buffer.Length > 0 ? trimmed.Trim() : trimmed);
            yield return buffer.ToString();
            buffer.Clear();
        }
        if (buffer.Length > 0)
            yield return buffer.ToString();
    }

    private static (string Name, string Value) SplitNameValue(string line)
    {
        if (line.StartsWith('@'))
            return ("", line[(line.IndexOf('=') + 1)..]);
        if (!line.StartsWith('"'))
            throw new FormatException($"Unexpected line: {line}");
        // Ad içinde kaçışlı tırnak olabilir: "a\"b"=...
        var i = 1;
        var name = new StringBuilder();
        while (i < line.Length && line[i] != '"')
        {
            if (line[i] == '\\' && i + 1 < line.Length)
                i++;
            name.Append(line[i]);
            i++;
        }
        var equals = line.IndexOf('=', i);
        return (name.ToString(), line[(equals + 1)..].Trim());
    }

    private static RegValue ParseValue(string text)
    {
        if (text.StartsWith("dword:", StringComparison.OrdinalIgnoreCase))
            return new RegValue(RegValueKind.DWord, unchecked((int)uint.Parse(text[6..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
        if (text.StartsWith("hex:", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = text[4..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(b => byte.Parse(b, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
            return new RegValue(RegValueKind.Binary, bytes);
        }
        if (text.StartsWith('"') && text.EndsWith('"'))
            return new RegValue(RegValueKind.String, text[1..^1].Replace("\\\\", "\\", StringComparison.Ordinal).Replace("\\\"", "\"", StringComparison.Ordinal));
        throw new FormatException($"Unsupported value: {text}");
    }
}
