namespace Mop.Core.DiskAnalysis;

public sealed record DeletedFileEntry(ulong RecordNumber, string Name, long Size, bool IsResident);

public interface IDeletedFileRecovery
{
    /// <summary>NTFS biriminin MFT'sindeki silinmiş dosyaları salt okunur listeler (yönetici gerekir).</summary>
    Task<IReadOnlyList<DeletedFileEntry>?> ScanDeletedAsync(char driveLetter, CancellationToken cancellationToken = default);

    /// <summary>Silinmiş bir MFT kaydını başka bir sürücüdeki hedef dosyaya kurtarır (kaynak birime asla yazılmaz).</summary>
    Task<bool> RecoverAsync(char driveLetter, ulong recordNumber, string destinationPath, CancellationToken cancellationToken = default);
}

/// <summary>Silinmiş dosya kurtarma güvenlik kuralları ve saf akış çıkarıcı.</summary>
public static class DeletedFileRecovery
{
    /// <summary>Kurtarılan dosya asla kaynak sürücüye yazılamaz (üzerine yazma riski).</summary>
    public static bool IsValidDestination(char sourceDrive, string? destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath) || !Path.IsPathFullyQualified(destinationPath))
            return false;
        var destDrive = char.ToUpperInvariant(destinationPath[0]);
        var srcDrive = char.ToUpperInvariant(sourceDrive);
        if (destDrive is < 'A' or > 'Z' || srcDrive is < 'A' or > 'Z')
            return false;
        return destDrive != srcDrive;
    }

    /// <summary>MFT kaydının içeriğini (resident ya da data run'lar üzerinden) çıktı akışına yazar.</summary>
    public static bool ExtractFromStream(Stream volumeStream, NtfsMftRecord record, long bytesPerCluster, Stream output)
    {
        if (record.IsDirectory || record.Size <= 0)
            return false;

        if (record.IsResident)
        {
            if (record.ResidentData is null || record.ResidentData.Length == 0)
                return false;
            var toWrite = (int)Math.Min(record.Size, record.ResidentData.Length);
            output.Write(record.ResidentData, 0, toWrite);
            return true;
        }

        if (record.DataRuns.Count == 0 || bytesPerCluster < 512)
            return false;

        long remaining = record.Size;
        var buffer = new byte[Math.Min(bytesPerCluster * 16, 256 * 1024)];
        var zeros = new byte[Math.Min(bytesPerCluster, 65536)];

        foreach (var run in record.DataRuns)
        {
            if (remaining <= 0)
                break;

            var runBytes = run.ClusterCount * bytesPerCluster;
            var toCopy = Math.Min(remaining, runBytes);

            if (run.IsSparse)
            {
                while (toCopy > 0)
                {
                    var chunk = (int)Math.Min(toCopy, zeros.Length);
                    output.Write(zeros, 0, chunk);
                    toCopy -= chunk;
                    remaining -= chunk;
                }
                continue;
            }

            var offset = run.StartCluster * bytesPerCluster;
            if (offset < 0 || offset >= volumeStream.Length)
                return false;

            volumeStream.Position = offset;
            while (toCopy > 0)
            {
                var chunk = (int)Math.Min(toCopy, buffer.Length);
                var read = volumeStream.Read(buffer, 0, chunk);
                if (read <= 0)
                    return false;
                output.Write(buffer, 0, read);
                toCopy -= read;
                remaining -= read;
            }
        }

        return remaining == 0;
    }
}
