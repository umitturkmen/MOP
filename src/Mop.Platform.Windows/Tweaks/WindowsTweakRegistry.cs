using Microsoft.Win32;
using Mop.Core.Tweaks;
using Win32Kind = Microsoft.Win32.RegistryValueKind;

namespace Mop.Platform.Windows.Tweaks;

/// <summary>Gerçek registry (64 bit görünüm). Sığ anahtarlar asla silinmez.</summary>
public sealed class WindowsTweakRegistry : ITweakRegistry
{
    public RegValue? Get(string key, string name)
    {
        using var opened = Open(key, writable: false);
        if (opened is null || !opened.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase))
            return null;
        var data = opened.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        return opened.GetValueKind(name) switch
        {
            Win32Kind.DWord => new RegValue(RegValueKind.DWord, (int)data!),
            Win32Kind.QWord => new RegValue(RegValueKind.QWord, (long)data!),
            Win32Kind.String => new RegValue(RegValueKind.String, (string)data!),
            Win32Kind.ExpandString => new RegValue(RegValueKind.ExpandString, (string)data!),
            Win32Kind.MultiString => new RegValue(RegValueKind.MultiString, (string[])data!),
            _ => new RegValue(RegValueKind.Binary, data as byte[] ?? []),
        };
    }

    public void Set(string key, string name, RegValue value)
    {
        using var opened = Create(key);
        opened.SetValue(name, value.Data, value.Kind switch
        {
            RegValueKind.DWord => Win32Kind.DWord,
            RegValueKind.QWord => Win32Kind.QWord,
            RegValueKind.ExpandString => Win32Kind.ExpandString,
            RegValueKind.MultiString => Win32Kind.MultiString,
            RegValueKind.Binary => Win32Kind.Binary,
            _ => Win32Kind.String,
        });
    }

    public void DeleteValue(string key, string name)
    {
        using var opened = Open(key, writable: true);
        opened?.DeleteValue(name, throwOnMissingValue: false);
    }

    public bool KeyExists(string key)
    {
        using var opened = Open(key, writable: false);
        return opened is not null;
    }

    public RegKeySnapshot? Snapshot(string key)
    {
        using var opened = Open(key, writable: false);
        if (opened is null)
            return null;
        var values = opened.GetValueNames()
            .Select(n => (Name: n, Value: Get(key, n)))
            .Where(v => v.Value is not null)
            .Select(v => new RegValueSnapshot(v.Name, v.Value!.Kind, TweakEngine.Encode(v.Value)))
            .ToList();
        var subKeys = opened.GetSubKeyNames().Select(s => Snapshot($@"{key}\{s}")).OfType<RegKeySnapshot>().ToList();
        return new RegKeySnapshot(key, values, subKeys);
    }

    public void DeleteKey(string key)
    {
        var (hive, sub) = Split(key);
        if (sub.Split('\\', StringSplitOptions.RemoveEmptyEntries).Length < 3)
            throw new InvalidOperationException($"Refusing to delete a shallow key: {key}");
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var parent = root.OpenSubKey(sub[..sub.LastIndexOf('\\')], writable: true);
        parent?.DeleteSubKeyTree(sub[(sub.LastIndexOf('\\') + 1)..], throwOnMissingSubKey: false);
    }

    public void Restore(RegKeySnapshot snapshot)
    {
        using (Create(snapshot.Key))
        {
        }
        foreach (var value in snapshot.Values)
            Set(snapshot.Key, value.Name, TweakEngine.Decode(value.Kind, value.Data));
        foreach (var child in snapshot.SubKeys)
            Restore(child);
    }

    private static RegistryKey? Open(string key, bool writable)
    {
        var (hive, sub) = Split(key);
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        return root.OpenSubKey(sub, writable);
    }

    private static RegistryKey Create(string key)
    {
        var (hive, sub) = Split(key);
        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        return root.CreateSubKey(sub, writable: true);
    }

    private static (RegistryHive Hive, string SubKey) Split(string key)
    {
        var separator = key.IndexOf('\\');
        var hive = (separator < 0 ? key : key[..separator]).ToUpperInvariant() switch
        {
            "HKCU" => RegistryHive.CurrentUser,
            "HKLM" => RegistryHive.LocalMachine,
            "HKCR" => RegistryHive.ClassesRoot,
            "HKU" => RegistryHive.Users,
            _ => throw new ArgumentException($"Unknown hive in {key}"),
        };
        return (hive, separator < 0 ? "" : key[(separator + 1)..]);
    }
}
