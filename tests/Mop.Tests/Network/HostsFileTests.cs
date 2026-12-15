using Mop.Core.Network;
using Mop.Platform.Windows.Network;
using Xunit;

namespace Mop.Tests.Network;

public sealed class HostsFileTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mop-hosts-tests-" + Guid.NewGuid().ToString("N")[..8]);

    public HostsFileTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Parse_reads_enabled_and_commented_entries_and_ignores_plain_comments()
    {
        const string text = """
            # Copyright (c) Microsoft Corp.
            # This is a sample HOSTS file.

            127.0.0.1   localhost
            # 127.0.0.1 dev.local # local dev
            ::1         ip6-localhost
            """;

        var entries = HostsFile.Parse(text);

        Assert.Equal(3, entries.Count);
        Assert.Equal(new HostsEntry("127.0.0.1", "localhost", null, true), entries[0]);
        Assert.Equal(new HostsEntry("127.0.0.1", "dev.local", "local dev", false), entries[1]);
        Assert.Equal(new HostsEntry("::1", "ip6-localhost", null, true), entries[2]);
    }

    [Fact]
    public void Merge_preserves_header_comments_and_writes_updated_entries()
    {
        const string original = """
            # Standard header
            127.0.0.1   old.local
            """;

        var merged = HostsFile.Merge(original,
        [
            new HostsEntry("127.0.0.1", "app.local", "my app", true),
            new HostsEntry("0.0.0.0", "disabled.local", null, false),
        ]);

        Assert.Contains("# Standard header", merged);
        Assert.DoesNotContain("old.local", merged);
        Assert.Contains("127.0.0.1\tapp.local # my app", merged);
        Assert.Contains("# 0.0.0.0\tdisabled.local", merged);
    }

    [Theory]
    [InlineData("127.0.0.1", "example.local", true)]
    [InlineData("::1", "localhost", true)]
    [InlineData("not-an-ip", "example.local", false)]
    [InlineData("127.0.0.1", "bad host", false)]
    [InlineData("127.0.0.1", "bad/host", false)]
    [InlineData("", "example.local", false)]
    public void IsValid_validates_ip_and_hostname(string ip, string host, bool expected)
    {
        Assert.Equal(expected, HostsFile.IsValid(ip, host));
    }

    [Fact]
    public void WindowsHostsEditor_SaveHere_creates_backup_and_writes_file()
    {
        var hostsPath = Path.Combine(_root, "hosts");
        var backupDir = Path.Combine(_root, "backups");
        File.WriteAllText(hostsPath, "# Header\n127.0.0.1 old.local\n");

        var ok = WindowsHostsEditor.SaveHere(
            [new HostsEntry("127.0.0.1", "new.local", "test", true)],
            hostsPath,
            backupDir);

        Assert.True(ok);
        var backups = Directory.GetFiles(backupDir, "hosts-*.bak");
        Assert.Single(backups);
        Assert.Contains("old.local", File.ReadAllText(backups[0]));

        var updated = HostsFile.Parse(File.ReadAllText(hostsPath));
        Assert.Single(updated);
        Assert.Equal("new.local", updated[0].Hostname);
    }
}
