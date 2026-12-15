using System.Net;
using System.Text;

namespace Mop.Core.Network;

public sealed record HostsEntry(string Ip, string Hostname, string? Comment, bool IsEnabled);

public interface IHostsEditor
{
    IReadOnlyList<HostsEntry> Load();

    /// <summary>Kaydetmeden önce yedek alır; yönetici yetkisi gerekir.</summary>
    Task<bool> SaveAsync(IReadOnlyList<HostsEntry> entries, CancellationToken cancellationToken = default);
}

/// <summary>
/// Windows hosts dosyasını okur, doğrular ve yorum satırlarını koruyarak günceller.
/// </summary>
public static class HostsFile
{
    public static IReadOnlyList<HostsEntry> Parse(string content)
    {
        var list = new List<HostsEntry>();
        foreach (var raw in content.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            if (TryParseLine(raw, out var entry))
                list.Add(entry);
        }
        return list;
    }

    /// <summary>
    /// Mevcut hosts dosyasının başındaki yorum bloklarını koruyarak yeni girdileri yazar.
    /// Eski girdi satırları yerine güncel <paramref name="entries"/> yazılır.
    /// </summary>
    public static string Merge(string originalContent, IEnumerable<HostsEntry> entries)
    {
        var sb = new StringBuilder();
        var preservedComments = new List<string>();
        foreach (var raw in originalContent.Split(["\r\n", "\n"], StringSplitOptions.None))
        {
            if (TryParseLine(raw, out _))
                continue;
            var trimmed = raw.Trim();
            if (trimmed.StartsWith('#'))
                preservedComments.Add(raw);
        }

        foreach (var comment in preservedComments)
            sb.AppendLine(comment);

        if (preservedComments.Count > 0)
            sb.AppendLine();

        foreach (var entry in entries)
        {
            if (!IsValid(entry.Ip, entry.Hostname))
                continue;
            var prefix = entry.IsEnabled ? "" : "# ";
            var suffix = string.IsNullOrWhiteSpace(entry.Comment) ? "" : $" # {entry.Comment.Trim()}";
            sb.AppendLine($"{prefix}{entry.Ip.Trim()}\t{entry.Hostname.Trim()}{suffix}");
        }

        return sb.ToString();
    }

    public static bool IsValid(string? ip, string? hostname)
    {
        if (string.IsNullOrWhiteSpace(ip) || string.IsNullOrWhiteSpace(hostname))
            return false;
        if (!IPAddress.TryParse(ip.Trim(), out _))
            return false;
        var host = hostname.Trim();
        if (host.Length is 0 or > 253)
            return false;
        foreach (var ch in host)
        {
            if (!(char.IsLetterOrDigit(ch) || ch is '-' or '.' or '_'))
                return false;
        }
        return true;
    }

    private static bool TryParseLine(string raw, out HostsEntry entry)
    {
        entry = default!;
        var line = raw.Trim();
        if (line.Length == 0)
            return false;

        var isEnabled = true;
        if (line.StartsWith('#'))
        {
            isEnabled = false;
            line = line[1..].TrimStart();
            if (line.Length == 0 || line.StartsWith('#'))
                return false;
        }

        string? comment = null;
        var hashIdx = line.IndexOf('#');
        if (hashIdx >= 0)
        {
            comment = line[(hashIdx + 1)..].Trim();
            if (comment.Length == 0)
                comment = null;
            line = line[..hashIdx].TrimEnd();
        }

        var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return false;

        var ip = parts[0];
        var host = parts[1];
        if (!IsValid(ip, host))
            return false;

        entry = new HostsEntry(ip, host, comment, isEnabled);
        return true;
    }
}
