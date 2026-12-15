using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Mop.Core.Abstractions;
using Mop.Core.DiskAnalysis;
using Mop.Core.Logging;

namespace Mop.Platform.Windows.DiskAnalysis;

/// <summary>
/// NTFS biriminin Master File Table ($MFT) yapısını salt okunur okuyarak saniyeler içinde disk ağacı üretir.
/// Birime asla yazma yapmaz. Yönetici yetkisi gerekir (ElevatedHost "mft-scan").
/// </summary>
public sealed partial class WindowsMftReader(IElevation? elevation) : IMftScanner
{
    public const string ElevatedCommandName = "mft-scan";

    private const uint GenericRead = 0x80000000;
    private const uint FileShareReadWriteDelete = 0x00000007;
    private const uint OpenExisting = 3;
    private const uint FsctlGetNtfsVolumeData = 0x00090064;

    [StructLayout(LayoutKind.Sequential)]
    internal struct NtfsVolumeData
    {
        public long VolumeSerialNumber;
        public long NumberSectors;
        public long TotalClusters;
        public long FreeClusters;
        public long TotalReserved;
        public uint BytesPerSector;
        public uint BytesPerCluster;
        public uint BytesPerFileRecordSegment;
        public uint ClustersPerFileRecordSegment;
        public long MftValidDataLength;
        public long MftStartLcn;
        public long Mft2StartLcn;
        public long MftZoneStart;
        public long MftZoneEnd;
    }

    public async Task<DiskNode?> ScanDriveAsync(char driveLetter, CancellationToken cancellationToken = default)
    {
        var letter = char.ToUpperInvariant(driveLetter);
        if (letter is < 'A' or > 'Z')
            return null;

        if (elevation is null || elevation.IsElevated)
            return await Task.Run(() => ScanHere(letter, cancellationToken), cancellationToken);

        var tempSnap = Path.Combine(Path.GetTempPath(), $"mop-mft-{Guid.NewGuid():N}.mopscan");
        try
        {
            var code = await elevation.RunElevatedAsync(ElevatedCommandName, [letter.ToString(), tempSnap], cancellationToken);
            if (code != ElevatedCommand.Ok || !File.Exists(tempSnap))
                return null;
            await using var fs = File.OpenRead(tempSnap);
            return DiskSnapshot.Load(fs);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            try { File.Delete(tempSnap); } catch { }
        }
    }

    /// <summary>Yetkili süreçte: sürücü harfi tek A-Z karakteri doğrulanır, salt okunur taranır ve snapshot yazılır.</summary>
    public static int ScanElevated(string driveArg, string outputPath)
    {
        if (driveArg.Length != 1 || char.ToUpperInvariant(driveArg[0]) is < 'A' or > 'Z')
            return ElevatedCommand.Failed;
        var root = ScanHere(char.ToUpperInvariant(driveArg[0]), CancellationToken.None);
        if (root is null)
            return ElevatedCommand.Failed;
        using var fs = File.Create(outputPath);
        DiskSnapshot.Save(root, fs);
        return ElevatedCommand.Ok;
    }

    internal static DiskNode? ScanHere(char driveLetter, CancellationToken cancellationToken)
    {
        var records = ReadMftRecords(driveLetter, includeData: false, onlyDeleted: false, maxRecords: int.MaxValue, cancellationToken, out _);
        if (records is null)
            return null;
        return NtfsMftParser.BuildTree($"{driveLetter}:\\", records);
    }

    internal static List<NtfsMftRecord>? ReadMftRecords(
        char driveLetter,
        bool includeData,
        bool onlyDeleted,
        int maxRecords,
        CancellationToken cancellationToken,
        out NtfsVolumeData volumeData)
    {
        volumeData = default;
        using var handle = OpenVolumeReadOnly(driveLetter);
        if (handle.IsInvalid)
        {
            Log.Warn($"Could not open volume {driveLetter}: for MFT read (err={Marshal.GetLastWin32Error()}).");
            return null;
        }

        if (!TryGetVolumeData(handle, out volumeData))
        {
            Log.Warn($"Volume {driveLetter}: is not NTFS or FSCTL_GET_NTFS_VOLUME_DATA failed.");
            return null;
        }

        var recordSize = (int)volumeData.BytesPerFileRecordSegment;
        var bytesPerCluster = (long)volumeData.BytesPerCluster;
        if (recordSize < 512 || recordSize > 65536 || bytesPerCluster < 512)
            return null;

        using var stream = new FileStream(handle, FileAccess.Read, bufferSize: 4096, isAsync: false);

        // Kayıt 0 ($MFT) okunarak MFT'nin kendi cluster run'ları bulunur (parçalanmış MFT desteği).
        var mft0Buf = new byte[recordSize];
        stream.Position = volumeData.MftStartLcn * bytesPerCluster;
        if (ReadExact(stream, mft0Buf) < recordSize)
            return null;

        var mft0 = NtfsMftParser.ParseRecord(mft0Buf, 0, includeData: true);
        IReadOnlyList<DataRun> mftRuns = mft0 is { DataRuns.Count: > 0 }
            ? mft0.DataRuns
            : [new DataRun(volumeData.MftStartLcn, (volumeData.MftValidDataLength + bytesPerCluster - 1) / bytesPerCluster, IsSparse: false)];

        var records = new List<NtfsMftRecord>(capacity: onlyDeleted ? 256 : 65536);
        var chunkSize = Math.Max(recordSize * 512, 1024 * 1024); // ~512 KB - 1 MB
        var buffer = new byte[chunkSize];
        ulong recordIndex = 0;
        var totalRecords = (ulong)(volumeData.MftValidDataLength / recordSize);

        foreach (var run in mftRuns)
        {
            if (cancellationToken.IsCancellationRequested || records.Count >= maxRecords || recordIndex >= totalRecords)
                break;

            var runBytes = run.ClusterCount * bytesPerCluster;
            if (run.IsSparse)
            {
                recordIndex += (ulong)(runBytes / recordSize);
                continue;
            }

            stream.Position = run.StartCluster * bytesPerCluster;
            long remaining = runBytes;
            while (remaining >= recordSize && recordIndex < totalRecords && records.Count < maxRecords)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var toRead = (int)Math.Min(remaining, buffer.Length);
                toRead -= toRead % recordSize;
                if (toRead <= 0)
                    break;

                var read = ReadExact(stream, buffer.AsSpan(0, toRead));
                if (read < recordSize)
                    break;

                for (var off = 0; off + recordSize <= read && recordIndex < totalRecords; off += recordSize, recordIndex++)
                {
                    if (recordIndex < 16)
                        continue;
                    var slice = buffer.AsSpan(off, recordSize);
                    // Hızlı ön filtre: "FILE" imzası ve silinmiş/aktif bayrağı
                    if (slice[0] != (byte)'F' || slice[1] != (byte)'I' || slice[2] != (byte)'L' || slice[3] != (byte)'E')
                        continue;
                    var inUse = (slice[0x16] & 0x01) != 0;
                    if (onlyDeleted && inUse)
                        continue;
                    if (!onlyDeleted && !inUse)
                        continue;

                    var parsed = NtfsMftParser.ParseRecord(slice, recordIndex, includeData: includeData);
                    if (parsed is not null)
                    {
                        records.Add(parsed);
                        if (records.Count >= maxRecords)
                            break;
                    }
                }
                remaining -= read;
            }
        }

        Log.Info($"MFT read on {driveLetter}: completed ({records.Count} records, deletedOnly={onlyDeleted}).");
        return records;
    }

    internal static SafeFileHandle OpenVolumeReadOnly(char driveLetter) =>
        CreateFileW($@"\\.\{char.ToUpperInvariant(driveLetter)}:", GenericRead, FileShareReadWriteDelete, 0, OpenExisting, 0, 0);

    internal static unsafe bool TryGetVolumeData(SafeFileHandle handle, out NtfsVolumeData data)
    {
        data = default;
        fixed (NtfsVolumeData* ptr = &data)
        {
            return DeviceIoControl(
                handle,
                FsctlGetNtfsVolumeData,
                0, 0,
                (nint)ptr, (uint)sizeof(NtfsVolumeData),
                out _, 0);
        }
    }

    internal static int ReadExact(Stream stream, Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var n = stream.Read(buffer[total..]);
            if (n <= 0)
                break;
            total += n;
        }
        return total;
    }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        nint lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        nint hTemplateFile);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(
        SafeFileHandle hDevice,
        uint dwIoControlCode,
        nint lpInBuffer,
        uint nInBufferSize,
        nint lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        nint lpOverlapped);
}
