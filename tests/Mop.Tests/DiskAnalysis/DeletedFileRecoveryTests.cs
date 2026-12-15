using System.Text;
using Mop.Core.DiskAnalysis;
using Xunit;

namespace Mop.Tests.DiskAnalysis;

public sealed class DeletedFileRecoveryTests
{
    [Theory]
    [InlineData('C', @"D:\Recovered\doc.txt", true)]
    [InlineData('C', @"C:\Recovered\doc.txt", false)]
    [InlineData('c', @"c:\temp\a.bin", false)]
    [InlineData('D', "relative.txt", false)]
    [InlineData('C', "", false)]
    public void IsValidDestination_forbids_recovering_to_same_drive(char sourceDrive, string destPath, bool expected)
    {
        Assert.Equal(expected, DeletedFileRecovery.IsValidDestination(sourceDrive, destPath));
    }

    [Fact]
    public void ExtractFromStream_recovers_resident_file()
    {
        var payload = Encoding.UTF8.GetBytes("Recovered resident content");
        var rec = new NtfsMftRecord(100, 5, "note.txt", false, false, payload.Length, true, payload, []);

        using var volume = new MemoryStream();
        using var output = new MemoryStream();
        var ok = DeletedFileRecovery.ExtractFromStream(volume, rec, bytesPerCluster: 4096, output);

        Assert.True(ok);
        Assert.Equal(payload, output.ToArray());
    }

    [Fact]
    public void ExtractFromStream_recovers_non_resident_multi_run_and_sparse_file()
    {
        const int clusterSize = 512;
        var volumeBytes = new byte[clusterSize * 10];
        var part1 = Enumerable.Repeat((byte)'A', clusterSize).ToArray();
        var part2 = Enumerable.Repeat((byte)'B', 200).ToArray();
        part1.CopyTo(volumeBytes, clusterSize * 2); // cluster 2
        part2.CopyTo(volumeBytes, clusterSize * 5); // cluster 5

        // Cluster 2 (512B 'A') + Sparse 1 cluster (512B 0x00) + Cluster 5 (ilk 200B 'B') = 1224 bayt
        var rec = new NtfsMftRecord(
            RecordNumber: 200,
            ParentRecordNumber: 5,
            Name: "data.bin",
            IsDirectory: false,
            IsInUse: false,
            Size: 512 + 512 + 200,
            IsResident: false,
            ResidentData: null,
            DataRuns:
            [
                new DataRun(2, 1, false),
                new DataRun(0, 1, true),
                new DataRun(5, 1, false),
            ]);

        using var volume = new MemoryStream(volumeBytes);
        using var output = new MemoryStream();
        var ok = DeletedFileRecovery.ExtractFromStream(volume, rec, clusterSize, output);

        Assert.True(ok);
        var result = output.ToArray();
        Assert.Equal(1224, result.Length);
        Assert.All(result[..512], b => Assert.Equal((byte)'A', b));
        Assert.All(result[512..1024], b => Assert.Equal((byte)0, b));
        Assert.All(result[1024..], b => Assert.Equal((byte)'B', b));
    }
}
