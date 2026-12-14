using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mop.Core.Cleaning;

/// <summary>
/// Ayar dosyalarından tek bir kaydı siler (BleachBit'in json ve ini komutları).
/// JSON adresi "a/b/c" biçimindedir; "*" o seviyedeki her anahtarla eşleşir.
/// </summary>
public static class ConfigFileEditor
{
    public static bool JsonHas(string path, string address) => ReadJson(path) is { } root && Remove(root, address.Split('/'), dryRun: true);

    public static bool JsonDelete(string path, string address)
    {
        if (ReadJson(path) is not { } root || !Remove(root, address.Split('/'), dryRun: false))
            return false;
        File.WriteAllText(path, root.ToJsonString(), new UTF8Encoding(false));
        return true;
    }

    private static JsonNode? ReadJson(string path)
    {
        try
        {
            return JsonNode.Parse(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool Remove(JsonNode node, ReadOnlySpan<string> keys, bool dryRun)
    {
        if (node is not JsonObject obj || keys.IsEmpty)
            return false;
        var key = keys[0];
        var rest = keys[1..];
        var matches = key == "*" ? obj.Select(p => p.Key).ToList() : obj.ContainsKey(key) ? [key] : [];
        var changed = false;
        foreach (var match in matches)
        {
            if (!rest.IsEmpty)
            {
                changed |= obj[match] is { } child && Remove(child, rest, dryRun);
            }
            else
            {
                if (!dryRun)
                    obj.Remove(match);
                changed = true;
            }
        }
        return changed;
    }

    public static bool IniHas(string path, string section, string? parameter) => EditIni(path, section, parameter, dryRun: true);

    public static bool IniDelete(string path, string section, string? parameter) => EditIni(path, section, parameter, dryRun: false);

    /// <summary>Satır satır düzenler; yorumlar ve diğer bölümler olduğu gibi kalır.</summary>
    private static bool EditIni(string path, string section, string? parameter, bool dryRun)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        var hasBom = bytes.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]);
        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, hasBom ? 3 : 0, bytes.Length - (hasBom ? 3 : 0));
        }
        catch (DecoderFallbackException)
        {
            return false; // UTF-8 olmayan dosyaya dokunulmaz.
        }

        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Split(newline);
        var kept = new List<string>(lines.Length);
        string? current = null;
        var changed = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
                current = trimmed[1..^1];

            var inSection = current == section;
            if (inSection && parameter is null)
            {
                changed = true; // Bölümün başlığı ve tüm satırları atılır.
                continue;
            }
            if (inSection && parameter is not null && !trimmed.StartsWith('[')
                && trimmed.Split('=', 2)[0].Trim() == parameter && trimmed.Contains('='))
            {
                changed = true;
                continue;
            }
            kept.Add(line);
        }

        if (changed && !dryRun)
            File.WriteAllText(path, string.Join(newline, kept), new UTF8Encoding(hasBom));
        return changed;
    }
}
