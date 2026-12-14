using System.Text.Json;
using System.Text.Json.Serialization;
using Mop.Core.Logging;

namespace Mop.Core.Tweaks;

/// <summary>Bir gizlilik/sadeleştirme ayarı: uygulama ve (varsa) Win11Debloat'ın geri alma işlemleri.</summary>
public sealed class TweakDefinition
{
    public required string Id { get; init; }
    public required string Category { get; init; }
    public required string Label { get; init; }
    public string? Description { get; init; }
    public required IReadOnlyList<RegOperation> Apply { get; init; }
    public IReadOnlyList<RegOperation>? Undo { get; init; }
    public bool RequiresReboot { get; init; }
    public bool Recommended { get; init; }
    public int Priority { get; init; } = int.MaxValue;

    /// <summary>HKLM'ye yazıyorsa yönetici gerekir.</summary>
    public bool RequiresAdmin => Apply.Any(o => o.Key.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Registry erişimi; Windows'ta gerçek registry, testlerde bellek.</summary>
public interface ITweakRegistry
{
    RegValue? Get(string key, string name);
    void Set(string key, string name, RegValue value);
    void DeleteValue(string key, string name);
    bool KeyExists(string key);
    RegKeySnapshot? Snapshot(string key);
    void DeleteKey(string key);
    void Restore(RegKeySnapshot snapshot);
}

/// <summary>Bir anahtarın tam kopyası (anahtar silen ayarlar geri alınabilsin diye).</summary>
public sealed record RegKeySnapshot(string Key, List<RegValueSnapshot> Values, List<RegKeySnapshot> SubKeys);

public sealed record RegValueSnapshot(string Name, RegValueKind Kind, string Data);

/// <summary>Ayar uygulanmadan önceki hal: dokunulan her değer ve silinen her anahtar.</summary>
public sealed class TweakBackup
{
    public string TweakId { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public List<ValueBackup> Values { get; set; } = [];
    public List<RegKeySnapshot> DeletedKeys { get; set; } = [];
}

public sealed record ValueBackup(string Key, string Name, bool Existed, RegValueKind? Kind, string? Data);

[JsonSerializable(typeof(TweakBackup))]
public sealed partial class TweakJsonContext : JsonSerializerContext;

/// <summary>
/// Ayarları uygular ve geri alır. Uygulamadan önce dokunulacak her şeyin önceki hali saklanır;
/// geri alma bu kayda döner (Win11Debloat'ın "varsayılan sanılan değeri yaz" yöntemi sadece kayıt yoksa kullanılır).
/// </summary>
public sealed class TweakEngine(ITweakRegistry registry, string backupFolder)
{
    /// <summary>
    /// Tüm işlemler şu an geçerliyse uygulanmış sayılır. Normal kullanıcının okuyamadığı bir anahtar varsa
    /// (ör. NetworkService'in ayarları) null döner: bilinmiyor.
    /// </summary>
    public bool? IsApplied(TweakDefinition tweak)
    {
        try
        {
            return tweak.Apply.All(operation => operation.Kind switch
            {
                RegOperationKind.SetValue => operation.Value!.SameAs(registry.Get(operation.Key, operation.Name!)),
                RegOperationKind.DeleteValue => registry.Get(operation.Key, operation.Name!) is null,
                RegOperationKind.DeleteKey => !registry.KeyExists(operation.Key),
                _ => false,
            });
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool HasBackup(TweakDefinition tweak) => File.Exists(BackupPath(tweak.Id));

    public void Apply(TweakDefinition tweak)
    {
        // Var olan bir yedeğin üzerine yazılmaz: ilk uygulamadan önceki gerçek hal korunur.
        if (!HasBackup(tweak))
            SaveBackup(tweak);
        Run(tweak.Apply);
        Log.Info($"Tweak '{tweak.Id}' applied.");
    }

    public void Revert(TweakDefinition tweak)
    {
        var path = BackupPath(tweak.Id);
        if (File.Exists(path) && JsonSerializer.Deserialize(File.ReadAllText(path), TweakJsonContext.Default.TweakBackup) is { } backup)
        {
            foreach (var key in backup.DeletedKeys)
                registry.Restore(key);
            foreach (var value in backup.Values)
            {
                if (value.Existed)
                    registry.Set(value.Key, value.Name, Decode(value.Kind!.Value, value.Data!));
                else
                    registry.DeleteValue(value.Key, value.Name);
            }
            File.Delete(path);
            Log.Info($"Tweak '{tweak.Id}' reverted from backup.");
            return;
        }
        if (tweak.Undo is { } undo)
        {
            Run(undo);
            Log.Info($"Tweak '{tweak.Id}' reverted with its undo file.");
        }
    }

    private void Run(IEnumerable<RegOperation> operations)
    {
        foreach (var operation in operations)
        {
            switch (operation.Kind)
            {
                case RegOperationKind.SetValue:
                    registry.Set(operation.Key, operation.Name!, operation.Value!);
                    break;
                case RegOperationKind.DeleteValue:
                    registry.DeleteValue(operation.Key, operation.Name!);
                    break;
                case RegOperationKind.DeleteKey:
                    registry.DeleteKey(operation.Key);
                    break;
            }
        }
    }

    private void SaveBackup(TweakDefinition tweak)
    {
        var backup = new TweakBackup { TweakId = tweak.Id, CreatedUtc = DateTime.UtcNow };
        foreach (var operation in tweak.Apply)
        {
            if (operation.Kind == RegOperationKind.DeleteKey)
            {
                if (registry.Snapshot(operation.Key) is { } snapshot)
                    backup.DeletedKeys.Add(snapshot);
                continue;
            }
            if (backup.Values.Any(v => v.Key.Equals(operation.Key, StringComparison.OrdinalIgnoreCase) && v.Name == operation.Name))
                continue;
            var current = registry.Get(operation.Key, operation.Name!);
            backup.Values.Add(current is null
                ? new ValueBackup(operation.Key, operation.Name!, false, null, null)
                : new ValueBackup(operation.Key, operation.Name!, true, current.Kind, Encode(current)));
        }
        Directory.CreateDirectory(backupFolder);
        File.WriteAllText(BackupPath(tweak.Id), JsonSerializer.Serialize(backup, TweakJsonContext.Default.TweakBackup));
    }

    private string BackupPath(string id) => Path.Combine(backupFolder, $"{id}.json");

    public static string Encode(RegValue value) => value.Kind switch
    {
        RegValueKind.DWord => ((int)value.Data).ToString(System.Globalization.CultureInfo.InvariantCulture),
        RegValueKind.QWord => ((long)value.Data).ToString(System.Globalization.CultureInfo.InvariantCulture),
        RegValueKind.Binary => Convert.ToHexString((byte[])value.Data),
        RegValueKind.MultiString => string.Join('\0', (string[])value.Data),
        _ => (string)value.Data,
    };

    public static RegValue Decode(RegValueKind kind, string data) => kind switch
    {
        RegValueKind.DWord => new RegValue(kind, int.Parse(data, System.Globalization.CultureInfo.InvariantCulture)),
        RegValueKind.QWord => new RegValue(kind, long.Parse(data, System.Globalization.CultureInfo.InvariantCulture)),
        RegValueKind.Binary => new RegValue(kind, Convert.FromHexString(data)),
        RegValueKind.MultiString => new RegValue(kind, data.Length == 0 ? Array.Empty<string>() : data.Split('\0')),
        _ => new RegValue(kind, data),
    };
}
