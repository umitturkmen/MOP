using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.DiskAnalysis;
using Mop.Core.Logging;

namespace Mop.Platform.Windows.DiskAnalysis;

[JsonSerializable(typeof(List<DeletedFileEntry>))]
internal sealed partial class DeletedRecoveryJsonContext : JsonSerializerContext;

/// <summary>
/// NTFS MFT içindeki silinmiş dosya kayıtlarını salt okunur listeler ve başka bir sürücüye kurtarır.
/// </summary>
public sealed class WindowsDeletedRecovery(IElevation? elevation) : IDeletedFileRecovery
{
    public const string ScanCommandName = "mft-deleted";
    public const string RecoverCommandName = "mft-recover";

    public async Task<IReadOnlyList<DeletedFileEntry>?> ScanDeletedAsync(char driveLetter, CancellationToken cancellationToken = default)
    {
        var letter = char.ToUpperInvariant(driveLetter);
        if (letter is < 'A' or > 'Z')
            return null;

        if (elevation is null || elevation.IsElevated)
            return await Task.Run(() => ScanDeletedHere(letter, cancellationToken), cancellationToken);

        var tempJson = Path.Combine(Path.GetTempPath(), $"mop-deleted-{Guid.NewGuid():N}.json");
        try
        {
            var code = await elevation.RunElevatedAsync(ScanCommandName, [letter.ToString(), tempJson], cancellationToken);
            if (code != ElevatedCommand.Ok || !File.Exists(tempJson))
                return null;
            return JsonSerializer.Deserialize(await File.ReadAllTextAsync(tempJson, cancellationToken), DeletedRecoveryJsonContext.Default.ListDeletedFileEntry) ?? [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            try { File.Delete(tempJson); } catch { }
        }
    }

    public async Task<bool> RecoverAsync(char driveLetter, ulong recordNumber, string destinationPath, CancellationToken cancellationToken = default)
    {
        var letter = char.ToUpperInvariant(driveLetter);
        if (!DeletedFileRecovery.IsValidDestination(letter, destinationPath))
            return false;

        if (elevation is null || elevation.IsElevated)
            return await Task.Run(() => RecoverHere(letter, recordNumber, destinationPath), cancellationToken);

        try
        {
            var code = await elevation.RunElevatedAsync(RecoverCommandName, [letter.ToString(), recordNumber.ToString(), destinationPath], cancellationToken);
            return code == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    public static int ScanDeletedElevated(string driveArg, string outputPath)
    {
        if (driveArg.Length != 1 || char.ToUpperInvariant(driveArg[0]) is < 'A' or > 'Z')
            return ElevatedCommand.Failed;
        var list = ScanDeletedHere(char.ToUpperInvariant(driveArg[0]), CancellationToken.None);
        if (list is null)
            return ElevatedCommand.Failed;
        File.WriteAllText(outputPath, JsonSerializer.Serialize(list, DeletedRecoveryJsonContext.Default.ListDeletedFileEntry));
        return ElevatedCommand.Ok;
    }

    public static int RecoverElevated(string driveArg, string recordArg, string destinationPath)
    {
        if (driveArg.Length != 1 || char.ToUpperInvariant(driveArg[0]) is < 'A' or > 'Z')
            return ElevatedCommand.Failed;
        if (!ulong.TryParse(recordArg, out var recordNumber) || recordNumber < 16)
            return ElevatedCommand.Failed;
        var letter = char.ToUpperInvariant(driveArg[0]);
        if (!DeletedFileRecovery.IsValidDestination(letter, destinationPath))
            return ElevatedCommand.Failed;
        return RecoverHere(letter, recordNumber, destinationPath) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
    }

    private static List<DeletedFileEntry>? ScanDeletedHere(char driveLetter, CancellationToken ct)
    {
        var records = WindowsMftReader.ReadMftRecords(driveLetter, includeData: false, onlyDeleted: true, maxRecords: 2000, ct, out _);
        if (records is null)
            return null;

        return records
            .Where(r => !r.IsDirectory && r.Size > 0 && !r.Name.StartsWith('$'))
            .OrderByDescending(r => r.Size)
            .Select(r => new DeletedFileEntry(r.RecordNumber, r.Name, r.Size, r.IsResident))
            .ToList();
    }

    private static bool RecoverHere(char driveLetter, ulong recordNumber, string destinationPath)
    {
        var records = WindowsMftReader.ReadMftRecords(driveLetter, includeData: true, onlyDeleted: true, maxRecords: 50000, CancellationToken.None, out var volumeData);
        if (records is null)
            return false;

        var record = records.FirstOrDefault(r => r.RecordNumber == recordNumber);
        if (record is null)
            return false;

        using var handle = WindowsMftReader.OpenVolumeReadOnly(driveLetter);
        if (handle.IsInvalid)
            return false;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            using var volumeStream = new FileStream(handle, FileAccess.Read, bufferSize: 4096, isAsync: false);
            using var output = File.Create(destinationPath);
            var ok = DeletedFileRecovery.ExtractFromStream(volumeStream, record, volumeData.BytesPerCluster, output);
            Log.Info($"Recovered MFT record {recordNumber} ({record.Name}) from {driveLetter}: to {destinationPath}: {ok}.");
            return ok;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Recovering MFT record {recordNumber} failed.", ex);
            return false;
        }
    }
}
