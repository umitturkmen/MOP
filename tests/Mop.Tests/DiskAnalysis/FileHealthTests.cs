using System.IO.Compression;
using Mop.Core.DiskAnalysis;
using Xunit;

namespace Mop.Tests.DiskAnalysis;

public sealed class FileHealthTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mop-health-tests-" + Guid.NewGuid().ToString("N")[..8]);

    public FileHealthTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void InspectContent_detects_wrong_extension_from_magic_bytes()
    {
        var path = Path.Combine(_root, "photo.png");
        // JPEG başlığı ama .png uzantısı
        File.WriteAllBytes(path, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01]);

        var issue = FileHealthAnalyzer.InspectContent(path, ".png");

        Assert.NotNull(issue);
        Assert.Equal(FileIssueKind.WrongExtension, issue.Kind);
        Assert.Equal(".jpg", issue.SuggestedExtension);
    }

    [Fact]
    public void InspectContent_detects_corrupt_zip_and_accepts_valid_zip()
    {
        var badZip = Path.Combine(_root, "corrupt.zip");
        File.WriteAllBytes(badZip, [0x50, 0x4B, 0x03, 0x04, 0x00, 0x00, 0xFF, 0xFF]);

        var badIssue = FileHealthAnalyzer.InspectContent(badZip, ".zip");
        Assert.NotNull(badIssue);
        Assert.Equal(FileIssueKind.BrokenFile, badIssue.Kind);

        var goodZip = Path.Combine(_root, "good.zip");
        using (var archive = ZipFile.Open(goodZip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("hello.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("hi");
        }
        Assert.Null(FileHealthAnalyzer.InspectContent(goodZip, ".zip"));
    }

    [Fact]
    public void CheckFileName_flags_long_paths_and_bad_names()
    {
        Assert.NotNull(FileHealthAnalyzer.CheckFileName(@"C:\a\" + new string('x', 260) + ".txt"));
        Assert.NotNull(FileHealthAnalyzer.CheckFileName(@"C:\folder\CON.txt"));
        Assert.NotNull(FileHealthAnalyzer.CheckFileName(@"C:\folder\bad  spaces.txt"));
        Assert.Null(FileHealthAnalyzer.CheckFileName(@"C:\folder\normal-file_01.txt"));
    }

    [Fact]
    public void ExifStripper_detects_and_removes_APP1_EXIF_losslessly()
    {
        // Minimal geçerli JPEG: SOI + APP0 (JFIF) + APP1 (EXIF) + SOS + payload + EOI
        byte[] jpegWithExif =
        [
            0xFF, 0xD8,                                                 // SOI
            0xFF, 0xE0, 0x00, 0x06, (byte)'J', (byte)'F', (byte)'I', (byte)'F', // APP0
            0xFF, 0xE1, 0x00, 0x08, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00, // APP1 (EXIF)
            0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0x33,                   // SOS + scan data
            0xFF, 0xD9,                                                 // EOI
        ];

        var path = Path.Combine(_root, "sample.jpg");
        File.WriteAllBytes(path, jpegWithExif);

        Assert.True(ExifStripper.HasMetadata(path));
        Assert.True(ExifStripper.StripFileInPlace(path));
        Assert.False(ExifStripper.HasMetadata(path));

        var stripped = File.ReadAllBytes(path);
        // SOI, APP0 ve SOS+EOI korunmuş olmalı, APP1 (0xFF 0xE1) gitmiş olmalı
        Assert.Equal(0xFF, stripped[0]);
        Assert.Equal(0xD8, stripped[1]);
        Assert.Contains((byte)'J', stripped);
        Assert.DoesNotContain((byte)'E', stripped);
        Assert.Equal(0xFF, stripped[^2]);
        Assert.Equal(0xD9, stripped[^1]);
    }
}
