using Mop.Core.Logging;

namespace Mop.Core.Cleaning;

/// <summary>Temizliğin sonucu. Yetkili süreçten JSON olarak da döner.</summary>
public sealed class CleanReport
{
    public long BytesFreed { get; set; }
    public long ItemsDeleted { get; set; }

    /// <summary>Kullanımda olduğu ya da erişilemediği için silinemeyen öğeler.</summary>
    public long ItemsFailed { get; set; }

    /// <summary>Yetkili temizlik istendi ama kullanıcı onay vermedi.</summary>
    public bool ElevationDeclined { get; set; }

    public void Add(CleanReport other)
    {
        BytesFreed += other.BytesFreed;
        ItemsDeleted += other.ItemsDeleted;
        ItemsFailed += other.ItemsFailed;
        ElevationDeclined |= other.ElevationDeclined;
    }
}

/// <summary>Analizde bulunanları siler. Her silmeden hemen önce güvenlik kapısı yeniden sorulur.</summary>
public sealed class CleanupExecutor(ICleaningPlatform platform)
{
    public CleanReport Execute(IEnumerable<OptionScanResult> scans, CancellationToken cancellationToken = default)
    {
        var report = new CleanReport();
        var directories = new List<string>();

        foreach (var scan in scans)
        {
            foreach (var target in scan.Files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (target.IsDirectory)
                {
                    directories.Add(target.Path);
                    continue;
                }
                if (DeleteFile(target.Path))
                {
                    report.BytesFreed += target.Size;
                    report.ItemsDeleted++;
                }
                else
                {
                    report.ItemsFailed++;
                }
            }

            foreach (var registry in scan.Registry)
            {
                if (platform.DeleteRegistry(registry.Key, registry.ValueName))
                    report.ItemsDeleted++;
                else
                    report.ItemsFailed++;
            }

            foreach (var edit in scan.Edits)
            {
                if (EditFile(edit))
                    report.ItemsDeleted++;
                else
                    report.ItemsFailed++;
            }

            // Sıra korunur: önce kayıtlar silinir, sonra aynı dosya küçültülür.
            foreach (var database in scan.Databases)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (platform.Guard.CanDelete(database.Path) && BrowserDatabases.Clean(database.Command, database.Path, platform.Guard.KeepCookies))
                {
                    report.BytesFreed += database.Bytes;
                    report.ItemsDeleted += database.Rows;
                }
                else
                {
                    report.ItemsFailed += Math.Max(1, database.Rows);
                }
            }

            foreach (var special in scan.Specials)
            {
                if (platform.RunSpecial(special))
                {
                    report.BytesFreed += scan.SpecialBytes;
                    report.ItemsDeleted += scan.SpecialItems;
                }
                else
                {
                    report.ItemsFailed += scan.SpecialItems;
                }
            }
        }

        // Klasörler en derinden başlayarak, sadece boşaldıysa silinir.
        foreach (var directory in directories.OrderByDescending(d => d.Length))
            DeleteEmptyDirectory(directory);

        Log.Info($"Cleanup finished: {report.ItemsDeleted} items, {report.BytesFreed} bytes freed, {report.ItemsFailed} failed.");
        return report;
    }

    private bool DeleteFile(string path)
    {
        if (!platform.Guard.CanDelete(path))
            return false;
        try
        {
            var attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.Directory))
                return false; // Analizden sonra dosya klasöre dönüşmüş; dokunma.
            if (attributes.HasFlag(FileAttributes.ReadOnly))
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            File.Delete(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return true; // Zaten silinmiş.
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // Kullanımda ya da yetki yok.
        }
    }

    private bool EditFile(EditTarget edit)
    {
        if (!platform.Guard.CanDelete(edit.Path))
            return false;
        try
        {
            return edit.Command == "json"
                ? ConfigFileEditor.JsonDelete(edit.Path, edit.Address!)
                : ConfigFileEditor.IniDelete(edit.Path, edit.Section!, edit.Parameter);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void DeleteEmptyDirectory(string path)
    {
        if (!platform.Guard.CanDelete(path))
            return;
        try
        {
            var info = new DirectoryInfo(path);
            if (!info.Exists)
                return;
            // Bağlantı ise sadece bağlantının kendisi kalkar; hedefe dokunulmaz.
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || !info.EnumerateFileSystemInfos().Any())
                info.Delete(recursive: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Boş değil ya da kullanımda: olduğu gibi kalır.
        }
    }
}
