using Mop.Core.Cleaning;
using Mop.Platform.Windows;

namespace Mop.Tests.Cleaning;

public sealed class ShredAndMoveTests
{
    [Fact]
    public void ShreddedFilesAndFoldersAreGoneAndProtectedOnesStay()
    {
        using var box = new Sandbox();
        var file = box.File(@"secret\a.txt", 3_000_000);
        box.File(@"secret\sub\b.txt", 10);
        var kept = box.File(@"protected\c.txt");
        var guard = new PathGuard([], [Path.Combine(box.Root, "protected")], caseInsensitive: true);

        Assert.Equal(2, Shredder.Shred([Path.Combine(box.Root, "secret"), kept], guard));
        Assert.False(Directory.Exists(Path.Combine(box.Root, "secret")));
        Assert.True(File.Exists(kept));
        Assert.False(File.Exists(file));
    }

    /// <summary>Başka bir sabit sürücü gerekir (D: gibi); orada geçici bir klasör açılır ve silinir.</summary>
    [Fact]
    public void FolderMovesToAnotherDriveLeavesJunctionAndComesBack()
    {
        var other = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady && d.DriveType == DriveType.Fixed && d.DriveFormat == "NTFS"
            && !d.Name.Equals(Path.GetPathRoot(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase));
        if (other is null)
            Assert.Skip("No second NTFS drive.");
        using var box = new Sandbox();
        box.File(@"Game\data\level1.pak", 50_000);
        box.File(@"Game\game.exe", 1000);
        var source = Path.Combine(box.Root, "Game");
        var parent = Path.Combine(other.RootDirectory.FullName, $"mop-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(parent);
        var guard = new PathGuard([], [], caseInsensitive: true);
        try
        {
            Assert.Equal(MoveResult.Moved, FolderMover.Move(source, parent, guard));
            Assert.Equal(Path.Combine(parent, "Game"), FolderMover.JunctionTarget(source));
            Assert.Equal(50_000, new FileInfo(Path.Combine(source, @"data\level1.pak")).Length); // Eski yol çalışır.

            using (File.OpenRead(Path.Combine(parent, @"Game\game.exe")))
                Assert.Equal(MoveResult.InUse, FolderMover.MoveBack(source));

            Assert.Equal(MoveResult.Moved, FolderMover.MoveBack(source));
            Assert.Null(FolderMover.JunctionTarget(source));
            Assert.True(File.Exists(Path.Combine(source, "game.exe")));
            Assert.False(Directory.Exists(Path.Combine(parent, "Game")));

            Assert.Equal(MoveResult.NotAllowed, FolderMover.Move(source, Path.Combine(box.Root, "x"), guard)); // Aynı sürücü.
        }
        finally
        {
            Directory.Delete(parent, recursive: true);
        }
    }
}
