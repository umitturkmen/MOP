using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Mop.Core.Formatting;
using Mop.Core.Hardware;

namespace Mop.Core.Diagnostics;

public sealed record SupportBundleResult(int LogFileCount, bool HasSettings, bool HasSystemReport);

/// <summary>
/// Destek istemek için günlük dosyaları, ayarlar ve sistem raporunu tek bir zip arşivinde toplar.
/// Kişisel kullanıcı klasörü yollarını arşiv içine yazmadan önce maskeler.
/// </summary>
public static class SupportBundle
{
    public static SupportBundleResult Create(
        Stream destination,
        string? logDir,
        string? settingsFile,
        string? systemReport,
        string appVersion,
        string? userProfile = null)
    {
        var profile = userProfile ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var logCount = 0;
        var hasSettings = false;
        var hasReport = false;

        using var zip = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true);

        if (!string.IsNullOrWhiteSpace(systemReport))
        {
            WriteTextEntry(zip, "system-report.txt", SanitizePersonalPaths(systemReport, profile));
            hasReport = true;
        }
        else
        {
            WriteTextEntry(zip, "system-report.txt", FormatSystemReport(null, appVersion));
            hasReport = true;
        }

        if (!string.IsNullOrEmpty(settingsFile) && File.Exists(settingsFile))
        {
            var settingsText = ReadSharedText(settingsFile);
            if (settingsText is not null)
            {
                WriteTextEntry(zip, "settings.json", SanitizePersonalPaths(settingsText, profile));
                hasSettings = true;
            }
        }

        if (!string.IsNullOrEmpty(logDir) && Directory.Exists(logDir))
        {
            var files = Directory.EnumerateFiles(logDir, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .Take(30);

            foreach (var file in files)
            {
                var content = ReadSharedText(file);
                if (content is null)
                    continue;
                WriteTextEntry(zip, $"logs/{Path.GetFileName(file)}", SanitizePersonalPaths(content, profile));
                logCount++;
            }
        }

        return new SupportBundleResult(logCount, hasSettings, hasReport);
    }

    public static string FormatSystemReport(HardwareSummary? summary, string appVersion, string? osDescription = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"MOP v{appVersion}");
        sb.AppendLine($"Date: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"OS: {osDescription ?? RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");

        if (summary is null)
            return sb.ToString();

        sb.AppendLine();
        sb.AppendLine($"CPU: {summary.Cpu}");
        sb.AppendLine($"Cores/Threads: {summary.Cores}/{summary.Threads} ({(summary.MaxClockMhz / 1000.0).ToString("N1", CultureInfo.InvariantCulture)} GHz)");
        sb.AppendLine($"RAM: {ByteSize.Format(summary.RamBytes)} (free: {ByteSize.Format(summary.FreeRamBytes)})");
        foreach (var gpu in summary.Gpus)
            sb.AppendLine($"GPU: {gpu.Name}{(gpu.DriverVersion is null ? "" : $" (driver {gpu.DriverVersion})")}");
        if (!string.IsNullOrWhiteSpace(summary.Board))
            sb.AppendLine($"Board: {summary.Board}");
        if (!string.IsNullOrWhiteSpace(summary.Bios))
            sb.AppendLine($"BIOS: {summary.Bios}");
        foreach (var battery in summary.Batteries)
            sb.AppendLine($"Battery: {battery.Name}{(battery.ChargePercent is { } p ? $" ({p}%)" : "")}");

        if (summary.Disks.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Disks:");
            foreach (var disk in summary.Disks)
            {
                var parts = new[] { disk.MediaType, disk.BusType, ByteSize.Format(disk.SizeBytes), disk.Health }
                    .Where(x => !string.IsNullOrWhiteSpace(x));
                sb.AppendLine($"  - {disk.Name}: {string.Join(", ", parts)}");
            }
        }

        return sb.ToString();
    }

    /// <summary>Kullanıcı profili yolunu hem düz hem JSON kaçışlı biçimde maskeler.</summary>
    public static string SanitizePersonalPaths(string text, string? userProfile)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(userProfile))
            return text;

        var trimmed = userProfile.TrimEnd('\\', '/');
        if (trimmed.Length == 0)
            return text;

        var result = text.Replace(trimmed, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        var jsonEscaped = trimmed.Replace("\\", "\\\\");
        if (!string.Equals(jsonEscaped, trimmed, StringComparison.Ordinal))
            result = result.Replace(jsonEscaped, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        var forwardSlashes = trimmed.Replace('\\', '/');
        if (!string.Equals(forwardSlashes, trimmed, StringComparison.Ordinal))
            result = result.Replace(forwardSlashes, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        return result;
    }

    private static string? ReadSharedText(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void WriteTextEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }
}
