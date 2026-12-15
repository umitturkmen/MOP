using System.Buffers.Binary;
using System.Text;

namespace Mop.Core.DiskAnalysis;

/// <summary>Non-resident NTFS $DATA attribute'undaki tek bir küme parçası (cluster run).</summary>
public readonly record struct DataRun(long StartCluster, long ClusterCount, bool IsSparse);

public sealed record NtfsMftRecord(
    ulong RecordNumber,
    ulong ParentRecordNumber,
    string Name,
    bool IsDirectory,
    bool IsInUse,
    long Size,
    bool IsResident,
    byte[]? ResidentData,
    IReadOnlyList<DataRun> DataRuns);

public interface IMftScanner
{
    /// <summary>NTFS biriminin MFT'sini salt okunur okuyarak hızlı disk ağacı üretir (yönetici yetkisi gerekir).</summary>
    Task<DiskNode?> ScanDriveAsync(char driveLetter, CancellationToken cancellationToken = default);
}

/// <summary>
/// NTFS Master File Table ($MFT) kayıtlarını (FILE0, USA fixup, $FILE_NAME 0x30, $DATA 0x80, data runs)
/// platformdan bağımsız ayrıştırır ve DiskNode ağacına dönüştürür.
/// </summary>
public static class NtfsMftParser
{
    public const ulong RootDirectoryRecord = 5;
    private const uint FileSignature = 0x454C4946; // "FILE"
    private const uint AttrFileName = 0x30;
    private const uint AttrData = 0x80;
    private const uint AttrEnd = 0xFFFFFFFF;

    /// <summary>
    /// Ham MFT kaydını ayrıştırır. Fixup için küçük bir kopya üzerinde çalışır (girdi değiştirilmez).
    /// </summary>
    public static NtfsMftRecord? ParseRecord(ReadOnlySpan<byte> rawRecord, ulong recordNumber, bool includeData = false)
    {
        if (rawRecord.Length < 48)
            return null;
        if (BinaryPrimitives.ReadUInt32LittleEndian(rawRecord) != FileSignature)
            return null;

        var buf = rawRecord.ToArray();
        ApplyFixups(buf);

        var flags = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x16, 2));
        var isInUse = (flags & 0x0001) != 0;
        var isDirectory = (flags & 0x0002) != 0;
        var attrOffset = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(0x14, 2));
        if (attrOffset < 42 || attrOffset >= buf.Length)
            return null;

        string? bestName = null;
        byte bestNamespace = 2; // DOS-only en düşük öncelik
        ulong parentRef = 0;
        long dataSize = 0;
        var isResident = true;
        byte[]? residentData = null;
        IReadOnlyList<DataRun> dataRuns = [];
        var hasMainData = false;

        var pos = (int)attrOffset;
        while (pos + 8 <= buf.Length)
        {
            var attrType = BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(pos, 4));
            if (attrType == AttrEnd)
                break;

            var attrLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(pos + 4, 4));
            if (attrLen < 16 || pos + attrLen > buf.Length)
                break;

            var nonResident = buf[pos + 8] != 0;
            var nameLen = buf[pos + 9];

            if (attrType == AttrFileName && !nonResident && pos + 24 <= buf.Length)
            {
                var contentLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(pos + 16, 4));
                var contentOff = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(pos + 20, 2));
                var cPos = pos + contentOff;
                if (contentLen >= 66 && cPos + 66 <= pos + attrLen)
                {
                    var pRef = BinaryPrimitives.ReadUInt64LittleEndian(buf.AsSpan(cPos, 8)) & 0x0000_FFFF_FFFF_FFFFUL;
                    var fnLen = buf[cPos + 64];
                    var fnNamespace = buf[cPos + 65];
                    if (fnLen > 0 && cPos + 66 + fnLen * 2 <= pos + attrLen)
                    {
                        // Win32 (1), Win32+DOS (3) veya POSIX (0) adını DOS-only (2) adına tercih et.
                        if (bestName is null || (bestNamespace == 2 && fnNamespace != 2))
                        {
                            bestName = Encoding.Unicode.GetString(buf, cPos + 66, fnLen * 2);
                            bestNamespace = fnNamespace;
                            parentRef = pRef;
                        }
                    }
                }
            }
            else if (attrType == AttrData && nameLen == 0 && !hasMainData)
            {
                hasMainData = true;
                if (!nonResident && pos + 24 <= buf.Length)
                {
                    var contentLen = (int)BinaryPrimitives.ReadUInt32LittleEndian(buf.AsSpan(pos + 16, 4));
                    var contentOff = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(pos + 20, 2));
                    dataSize = contentLen;
                    isResident = true;
                    if (includeData && contentLen > 0 && pos + contentOff + contentLen <= pos + attrLen)
                        residentData = buf.AsSpan(pos + contentOff, contentLen).ToArray();
                }
                else if (nonResident && pos + 64 <= buf.Length)
                {
                    isResident = false;
                    dataSize = BinaryPrimitives.ReadInt64LittleEndian(buf.AsSpan(pos + 48, 8));
                    if (dataSize < 0)
                        dataSize = 0;
                    if (includeData)
                    {
                        var runOff = BinaryPrimitives.ReadUInt16LittleEndian(buf.AsSpan(pos + 32, 2));
                        if (runOff > 0 && pos + runOff < pos + attrLen)
                            dataRuns = DecodeDataRuns(buf.AsSpan(pos + runOff, attrLen - runOff));
                    }
                }
            }

            pos += attrLen;
        }

        if (bestName is null)
            return null;

        return new NtfsMftRecord(
            recordNumber,
            parentRef,
            bestName,
            isDirectory,
            isInUse,
            dataSize,
            isResident,
            residentData,
            dataRuns);
    }

    /// <summary>NTFS Update Sequence Array (USA) fixup değerlerini her 512 baytlık sektör sonuna geri yazar.</summary>
    public static void ApplyFixups(Span<byte> record)
    {
        if (record.Length < 48)
            return;
        var usaOffset = BinaryPrimitives.ReadUInt16LittleEndian(record.Slice(0x04, 2));
        var usaCount = BinaryPrimitives.ReadUInt16LittleEndian(record.Slice(0x06, 2));
        if (usaCount < 2 || usaOffset + usaCount * 2 > record.Length)
            return;

        var seqNum = BinaryPrimitives.ReadUInt16LittleEndian(record.Slice(usaOffset, 2));
        for (var i = 1; i < usaCount; i++)
        {
            var sectorEnd = i * 512 - 2;
            if (sectorEnd + 2 > record.Length)
                break;
            if (BinaryPrimitives.ReadUInt16LittleEndian(record.Slice(sectorEnd, 2)) == seqNum)
            {
                record[sectorEnd] = record[usaOffset + i * 2];
                record[sectorEnd + 1] = record[usaOffset + i * 2 + 1];
            }
        }
    }

    /// <summary>Non-resident NTFS data run bayt dizisini (LCN, ClusterCount) listesine çözer.</summary>
    public static IReadOnlyList<DataRun> DecodeDataRuns(ReadOnlySpan<byte> runs)
    {
        var list = new List<DataRun>();
        var i = 0;
        long currentLcn = 0;
        while (i < runs.Length)
        {
            var header = runs[i++];
            if (header == 0)
                break;
            var lenSize = header & 0x0F;
            var offSize = (header >> 4) & 0x0F;
            if (lenSize == 0 || lenSize > 8 || offSize > 8 || i + lenSize + offSize > runs.Length)
                break;

            long clusterCount = 0;
            for (var b = 0; b < lenSize; b++)
                clusterCount |= (long)runs[i++] << (8 * b);

            if (offSize == 0)
            {
                list.Add(new DataRun(0, clusterCount, IsSparse: true));
                continue;
            }

            long relOffset = 0;
            for (var b = 0; b < offSize; b++)
                relOffset |= (long)runs[i++] << (8 * b);

            // İşaret genişletme (signed little-endian)
            if ((runs[i - 1] & 0x80) != 0 && offSize < 8)
                relOffset |= -1L << (8 * offSize);

            currentLcn += relOffset;
            if (clusterCount > 0 && currentLcn >= 0)
                list.Add(new DataRun(currentLcn, clusterCount, IsSparse: false));
        }
        return list;
    }

    /// <summary>Aktif MFT kayıtlarından tam DiskNode ağacını oluşturur.</summary>
    public static DiskNode BuildTree(string driveRoot, IReadOnlyList<NtfsMftRecord> records)
    {
        var normalizedRoot = driveRoot.EndsWith('\\') ? driveRoot : driveRoot + "\\";
        var root = new DiskNode(normalizedRoot, null);

        var dirInfo = new Dictionary<ulong, (ulong Parent, string Name)>();
        var filesByParent = new Dictionary<ulong, List<DiskFile>>();

        foreach (var rec in records)
        {
            if (!rec.IsInUse || rec.RecordNumber < 16)
                continue;
            if (rec.IsDirectory)
            {
                dirInfo[rec.RecordNumber] = (rec.ParentRecordNumber, rec.Name);
            }
            else
            {
                if (!filesByParent.TryGetValue(rec.ParentRecordNumber, out var list))
                {
                    list = [];
                    filesByParent[rec.ParentRecordNumber] = list;
                }
                list.Add(new DiskFile(rec.Name, rec.Size));
            }
        }

        var nodes = new Dictionary<ulong, DiskNode> { [RootDirectoryRecord] = root };
        var visiting = new HashSet<ulong>();

        DiskNode? GetOrCreateDir(ulong id)
        {
            if (nodes.TryGetValue(id, out var existing))
                return existing;
            if (!dirInfo.TryGetValue(id, out var info))
                return null;
            if (info.Parent == id || !visiting.Add(id))
                return null;
            var parent = GetOrCreateDir(info.Parent);
            visiting.Remove(id);
            if (parent is null)
                return null;
            var node = new DiskNode(info.Name, parent);
            parent.Directories.Add(node);
            nodes[id] = node;
            return node;
        }

        foreach (var id in dirInfo.Keys)
            _ = GetOrCreateDir(id);

        foreach (var (parentId, files) in filesByParent)
        {
            if (GetOrCreateDir(parentId) is { } dir)
                dir.Files = [.. files];
        }

        root.Aggregate();
        return root;
    }
}
