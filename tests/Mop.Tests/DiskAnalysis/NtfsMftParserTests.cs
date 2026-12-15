using System.Buffers.Binary;
using System.Text;
using Mop.Core.DiskAnalysis;
using Xunit;

namespace Mop.Tests.DiskAnalysis;

public sealed class NtfsMftParserTests
{
    [Fact]
    public void DecodeDataRuns_decodes_positive_negative_and_sparse_runs()
    {
        // Run 1: header 0x21 (len=1 byte: 0x10=16 clusters, off=2 bytes: 0x0100=256) -> LCN 256, len 16
        // Run 2: header 0x11 (len=1 byte: 0x08=8 clusters, off=1 byte: 0xF6=-10) -> LCN 246, len 8
        // Run 3: header 0x01 (len=1 byte: 0x04=4 clusters, off=0 sparse) -> Sparse, len 4
        // End: 0x00
        byte[] encoded = [0x21, 0x10, 0x00, 0x01, 0x11, 0x08, 0xF6, 0x01, 0x04, 0x00];
        var runs = NtfsMftParser.DecodeDataRuns(encoded);

        Assert.Equal(3, runs.Count);
        Assert.Equal(new DataRun(256, 16, false), runs[0]);
        Assert.Equal(new DataRun(246, 8, false), runs[1]);
        Assert.Equal(new DataRun(0, 4, true), runs[2]);
    }

    [Fact]
    public void ParseRecord_reads_synthetic_FILE_record_with_fixup_filename_and_resident_data()
    {
        var rec = BuildSyntheticRecord(
            name: "hello.txt",
            parentRecord: 5,
            isInUse: true,
            isDirectory: false,
            residentPayload: Encoding.UTF8.GetBytes("Hello NTFS!"));

        var parsed = NtfsMftParser.ParseRecord(rec, recordNumber: 42, includeData: true);

        Assert.NotNull(parsed);
        Assert.Equal(42UL, parsed.RecordNumber);
        Assert.Equal(5UL, parsed.ParentRecordNumber);
        Assert.Equal("hello.txt", parsed.Name);
        Assert.True(parsed.IsInUse);
        Assert.False(parsed.IsDirectory);
        Assert.True(parsed.IsResident);
        Assert.Equal(11, parsed.Size);
        Assert.Equal("Hello NTFS!", Encoding.UTF8.GetString(parsed.ResidentData!));
    }

    [Fact]
    public void BuildTree_reconstructs_directories_files_and_sizes()
    {
        var records = new[]
        {
            new NtfsMftRecord(20, 5, "Docs", true, true, 0, true, null, []),
            new NtfsMftRecord(21, 20, "a.txt", false, true, 100, true, null, []),
            new NtfsMftRecord(22, 20, "b.bin", false, true, 250, false, null, []),
            new NtfsMftRecord(23, 20, "deleted.txt", false, false, 999, true, null, []), // silinmiş -> aktif ağaçta olmamalı
        };

        var root = NtfsMftParser.BuildTree(@"C:\", records);

        Assert.Equal(@"C:\", root.FullPath);
        Assert.Single(root.Directories);
        Assert.Equal("Docs", root.Directories[0].Name);
        Assert.Equal(2, root.Directories[0].Files.Length);
        Assert.Equal(350, root.Size);
        Assert.Equal(2, root.FileCount);
    }

    internal static byte[] BuildSyntheticRecord(string name, ulong parentRecord, bool isInUse, bool isDirectory, byte[]? residentPayload)
    {
        var buf = new byte[1024];
        Encoding.ASCII.GetBytes("FILE").CopyTo(buf, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(0x04), 48); // USA offset
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(0x06), 3);  // USA count (seq + 2 sectors)
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(0x14), 56); // First attribute offset
        ushort flags = (ushort)((isInUse ? 1 : 0) | (isDirectory ? 2 : 0));
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(0x16), flags);

        // USA sequence = 0x0007
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(48), 7);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(50), 0x1234);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(52), 0x5678);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(510), 7);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(1022), 7);

        var pos = 56;
        // $FILE_NAME (0x30)
        var nameBytes = Encoding.Unicode.GetBytes(name);
        var fnContentLen = 66 + nameBytes.Length;
        var fnAttrLen = ((24 + fnContentLen) + 7) & ~7;
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos), 0x30);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos + 4), (uint)fnAttrLen);
        buf[pos + 8] = 0; // resident
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos + 16), (uint)fnContentLen);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(pos + 20), 24);
        BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(pos + 24), parentRecord);
        buf[pos + 24 + 64] = (byte)name.Length;
        buf[pos + 24 + 65] = 1; // Win32 namespace
        nameBytes.CopyTo(buf, pos + 24 + 66);
        pos += fnAttrLen;

        // $DATA (0x80) resident
        if (residentPayload is not null)
        {
            var dataAttrLen = ((24 + residentPayload.Length) + 7) & ~7;
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos), 0x80);
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos + 4), (uint)dataAttrLen);
            buf[pos + 8] = 0; // resident
            buf[pos + 9] = 0; // unnamed
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos + 16), (uint)residentPayload.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(pos + 20), 24);
            residentPayload.CopyTo(buf, pos + 24);
            pos += dataAttrLen;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(pos), 0xFFFFFFFF);
        return buf;
    }
}
