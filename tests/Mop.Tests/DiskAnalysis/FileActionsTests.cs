using Mop.Platform.Windows;
using Mop.Tests.Cleaning;

namespace Mop.Tests.DiskAnalysis;

public class FileActionsTests
{
    /// <summary>Gerçek Geri Dönüşüm Kutusu'na dosya bıraktığı için sadece elle çalıştırılır.</summary>
    [Fact(Explicit = true)]
    public void Files_go_to_the_recycle_bin_not_into_oblivion()
    {
        using var box = new Sandbox();
        var a = box.File("mop-recycle-test-a.tmp");
        var b = box.File("mop-recycle-test-b.tmp");

        Assert.True(new WindowsFileActions().MoveToRecycleBin([a, b]));

        Assert.False(File.Exists(a));
        Assert.False(File.Exists(b));
    }
}
