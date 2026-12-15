using Mop.Core.Tweaks;
using Mop.Tests.Cleaning;

namespace Mop.Tests.Tweaks;

/// <summary>Bellekte çalışan registry: testler gerçek registry'ye dokunmaz.</summary>
internal sealed class MemoryRegistry : ITweakRegistry
{
    private readonly Dictionary<string, Dictionary<string, RegValue>> _keys = new(StringComparer.OrdinalIgnoreCase);

    public RegValue? Get(string key, string name) =>
        _keys.TryGetValue(key, out var values) && values.TryGetValue(name, out var value) ? value : null;

    public void Set(string key, string name, RegValue value)
    {
        if (!_keys.TryGetValue(key, out var values))
            _keys[key] = values = new Dictionary<string, RegValue>(StringComparer.OrdinalIgnoreCase);
        values[name] = value;
    }

    public void DeleteValue(string key, string name)
    {
        if (_keys.TryGetValue(key, out var values))
            values.Remove(name);
    }

    public bool KeyExists(string key) => _keys.ContainsKey(key);

    public RegKeySnapshot? Snapshot(string key)
    {
        if (!_keys.TryGetValue(key, out var values))
            return null;
        var children = _keys.Keys.Where(k => k.StartsWith(key + "\\", StringComparison.OrdinalIgnoreCase) && !k[(key.Length + 1)..].Contains('\\'));
        return new RegKeySnapshot(key,
            values.Select(v => new RegValueSnapshot(v.Key, v.Value.Kind, TweakEngine.Encode(v.Value))).ToList(),
            children.Select(c => Snapshot(c)!).ToList());
    }

    public void DeleteKey(string key)
    {
        foreach (var k in _keys.Keys.Where(k => k.Equals(key, StringComparison.OrdinalIgnoreCase) || k.StartsWith(key + "\\", StringComparison.OrdinalIgnoreCase)).ToList())
            _keys.Remove(k);
    }

    public void Restore(RegKeySnapshot snapshot)
    {
        _keys[snapshot.Key] = snapshot.Values.ToDictionary(v => v.Name, v => TweakEngine.Decode(v.Kind, v.Data), StringComparer.OrdinalIgnoreCase);
        foreach (var child in snapshot.SubKeys)
            Restore(child);
    }

    public string Dump() => string.Join("\n", _keys.OrderBy(k => k.Key).SelectMany(k =>
        k.Value.OrderBy(v => v.Key).Select(v => $"{k.Key}|{v.Key}|{v.Value.Kind}|{TweakEngine.Encode(v.Value)}").Prepend(k.Key)));
}

public class RegFileTests
{
    [Fact]
    public void Reg_syntax_is_parsed()
    {
        const string text = """
            Windows Registry Editor Version 5.00

            ; yorum
            [HKEY_CURRENT_USER\Software\Test]
            "Enabled"=dword:00000001
            "Path"="C:\\Program Files\\x"
            @="default"
            "Old"=-
            "Blob"=hex:01,0a,\
              ff

            [-HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Gone]
            """;

        var ops = RegFile.Parse(text);

        Assert.Equal(6, ops.Count);
        Assert.Equal(new RegValue(RegValueKind.DWord, 1), ops[0].Value);
        Assert.Equal(@"HKCU\Software\Test", ops[0].Key);
        Assert.Equal(@"C:\Program Files\x", ops[1].Value!.Data);
        Assert.Equal("", ops[2].Name);
        Assert.Equal(RegOperationKind.DeleteValue, ops[3].Kind);
        Assert.Equal(new byte[] { 0x01, 0x0a, 0xff }, (byte[])ops[4].Value!.Data);
        Assert.Equal((RegOperationKind.DeleteKey, @"HKLM\SOFTWARE\Policies\Gone"), (ops[5].Kind, ops[5].Key));
    }
}

public class TweakEngineTests
{
    private static TweakDefinition Tweak(string reg, string? undo = null) => new()
    {
        Id = "t",
        Category = "c",
        Label = "T",
        Apply = RegFile.Parse(reg),
        Undo = undo is null ? null : RegFile.Parse(undo),
    };

    [Fact]
    public void Apply_then_revert_restores_exactly_the_previous_state()
    {
        using var box = new Sandbox();
        var registry = new MemoryRegistry();
        registry.Set(@"HKCU\Software\A", "Existing", new RegValue(RegValueKind.DWord, 7));
        registry.Set(@"HKCU\Software\A", "WillBeDeleted", new RegValue(RegValueKind.String, "keep me"));
        registry.Set(@"HKLM\SOFTWARE\Policies\Gone", "x", new RegValue(RegValueKind.DWord, 1));
        registry.Set(@"HKLM\SOFTWARE\Policies\Gone\Child", "y", new RegValue(RegValueKind.String, "deep"));
        var before = registry.Dump();
        var engine = new TweakEngine(registry, box.Root);
        var tweak = Tweak("""
            [HKEY_CURRENT_USER\Software\A]
            "Existing"=dword:00000000
            "New"=dword:00000001
            "WillBeDeleted"=-
            [-HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Gone]
            """);

        Assert.False(engine.IsApplied(tweak));
        engine.Apply(tweak);
        Assert.True(engine.IsApplied(tweak) == true);
        Assert.NotEqual(before, registry.Dump());

        engine.Revert(tweak);

        Assert.Equal(before, registry.Dump());
        Assert.False(engine.HasBackup(tweak));
    }

    [Fact]
    public void Applying_twice_keeps_the_original_backup()
    {
        using var box = new Sandbox();
        var registry = new MemoryRegistry();
        registry.Set(@"HKCU\Software\A", "V", new RegValue(RegValueKind.DWord, 5));
        var engine = new TweakEngine(registry, box.Root);
        var tweak = Tweak("[HKEY_CURRENT_USER\\Software\\A]\n\"V\"=dword:00000000");

        engine.Apply(tweak);
        engine.Apply(tweak);
        engine.Revert(tweak);

        Assert.Equal(5, registry.Get(@"HKCU\Software\A", "V")!.Data);
    }

    [Fact]
    public void Without_a_backup_the_undo_file_is_used()
    {
        using var box = new Sandbox();
        var registry = new MemoryRegistry();
        var engine = new TweakEngine(registry, box.Root);
        var tweak = Tweak("[HKEY_CURRENT_USER\\Software\\A]\n\"V\"=dword:00000000", undo: "[HKEY_CURRENT_USER\\Software\\A]\n\"V\"=dword:00000001");

        engine.Revert(tweak);

        Assert.Equal(1, registry.Get(@"HKCU\Software\A", "V")!.Data);
    }
}

public class WindowsTweakTests
{
    [Theory]
    [InlineData("tr")]
    [InlineData("en")]
    public void Catalog_loads_with_texts_for_this_windows(string language)
    {
        var (categories, tweaks) = Mop.Platform.Windows.Tweaks.WindowsTweakCatalog.Load(language, Environment.OSVersion.Version.Build);
        Assert.True(tweaks.Count >= 50, $"{tweaks.Count} tweaks");
        Assert.NotEmpty(categories);
        Assert.Contains(tweaks, t => t.Id == "DisableTelemetry" && t.Recommended && t.Undo is not null);
        Assert.All(tweaks, t => Assert.False(string.IsNullOrWhiteSpace(t.Label)));
        // MOP'un kendi ayarları da yüklenir, kategorileri gerçek ve kimlikleri benzersizdir.
        foreach (var id in new[] { "MopDisableOfficeTelemetry", "MopDisableNvidiaTelemetry", "MopDisableEdgeBloat", "MopEnableHags", "MopDisableMpo", "MopUacAlwaysNotify" })
        {
            var tweak = Assert.Single(tweaks, t => t.Id == id);
            Assert.Contains(categories, c => c.Id == tweak.Category);
            Assert.NotEmpty(tweak.Apply);
            Assert.NotEmpty(tweak.Undo!);
        }
        Assert.Equal(tweaks.Count, tweaks.DistinctBy(t => t.Id).Count());
    }

    [Fact]
    public void Every_bundled_reg_file_parses()
    {
        var assembly = typeof(Mop.Platform.Windows.Tweaks.WindowsTweakCatalog).Assembly;
        var names = assembly.GetManifestResourceNames().Where(n => n.EndsWith(".reg", StringComparison.Ordinal)).ToList();
        Assert.True(names.Count > 150);
        foreach (var name in names)
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!, detectEncodingFromByteOrderMarks: true);
            var text = reader.ReadToEnd();
            var exception = Record.Exception(() => RegFile.Parse(text));
            Assert.True(exception is null, $"{name}: {exception?.Message}");
        }
    }

    [Fact]
    public void Checking_whether_tweaks_are_applied_only_reads()
    {
        var (_, tweaks) = Mop.Platform.Windows.Tweaks.WindowsTweakCatalog.Load("en", Environment.OSVersion.Version.Build);
        using var box = new Sandbox();
        var engine = new TweakEngine(new Mop.Platform.Windows.Tweaks.WindowsTweakRegistry(), box.Root);
        foreach (var tweak in tweaks)
        {
            var exception = Record.Exception(() => engine.IsApplied(tweak));
            Assert.True(exception is null, $"{tweak.Id}: {exception?.Message}");
        }
    }

    [Fact]
    public void Real_registry_round_trip_in_mop_test_key()
    {
        const string root = @"HKCU\Software\MOP-Tests";
        var registry = new Mop.Platform.Windows.Tweaks.WindowsTweakRegistry();
        try
        {
            registry.Set($@"{root}\Key", "D", new RegValue(RegValueKind.DWord, 42));
            registry.Set($@"{root}\Key", "S", new RegValue(RegValueKind.ExpandString, "%TEMP%\\x"));
            registry.Set($@"{root}\Key\Sub", "M", new RegValue(RegValueKind.MultiString, new[] { "a", "b" }));
            var snapshot = registry.Snapshot($@"{root}\Key")!;

            registry.DeleteKey($@"{root}\Key");
            Assert.False(registry.KeyExists($@"{root}\Key"));

            registry.Restore(snapshot);
            Assert.Equal(42, registry.Get($@"{root}\Key", "D")!.Data);
            Assert.Equal("%TEMP%\\x", registry.Get($@"{root}\Key", "S")!.Data);
            Assert.Equal(new[] { "a", "b" }, (string[])registry.Get($@"{root}\Key\Sub", "M")!.Data);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\MOP-Tests", throwOnMissingSubKey: false);
        }
    }
}

public class ServiceTweakTests
{
    [Fact]
    public void Service_tweaks_only_touch_services_that_exist()
    {
        var registry = new Mop.Platform.Windows.Tweaks.WindowsTweakRegistry();
        var (categories, tweaks) = Mop.Platform.Windows.Tweaks.WindowsTweakCatalog.Load("tr", Environment.OSVersion.Version.Build);
        var services = tweaks.Where(t => t.Category == "Services").ToList();
        Assert.Contains(categories, c => c.Id == "Services");
        Assert.NotEmpty(services);
        Assert.All(services.SelectMany(t => t.Apply), o =>
        {
            Assert.StartsWith(@"HKLM\SYSTEM\CurrentControlSet\Services\", o.Key);
            Assert.True(registry.KeyExists(o.Key), o.Key);
            Assert.Equal("Start", o.Name);
        });
    }
}
