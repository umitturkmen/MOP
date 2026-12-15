namespace Mop.Core.Startup;

/// <summary>Sağ tık menüsünün göründüğü yer.</summary>
public enum ContextMenuScope
{
    Files,
    Folders,
    Background,
    Drives,
}

/// <param name="Id">Yetkili sürece giden sabit kimlik; öğe orada yeniden bulunur.</param>
/// <param name="IsHandler">Kabuk uzantısı (DLL); değilse komut çalıştıran menü öğesi.</param>
public sealed record ContextMenuItem(string Id, string Name, ContextMenuScope Scope, bool IsHandler, bool Enabled, bool RequiresAdmin, string? Target);

/// <summary>Üçüncü parti sağ tık menüsü öğeleri; silmeden kapatılır (LegacyDisable ya da Shell Extensions\Blocked).</summary>
public interface IContextMenuManager
{
    IReadOnlyList<ContextMenuItem> List();

    Task<bool> SetEnabledAsync(ContextMenuItem item, bool enabled, CancellationToken cancellationToken = default);
}

/// <summary>Kullanıcının MOP ile eklediği kısayol: Çalıştır (Win+R) komutu ya da masaüstü sağ tık öğesi.</summary>
public sealed record UserShortcut(string Name, string Target, bool IsRunCommand);

/// <summary>Sadece MOP'un eklediği kısayolları listeler ve siler (HKCU; yönetici gerekmez).</summary>
public interface IUserShortcuts
{
    IReadOnlyList<UserShortcut> List();

    bool Add(UserShortcut shortcut);

    bool Remove(UserShortcut shortcut);
}
