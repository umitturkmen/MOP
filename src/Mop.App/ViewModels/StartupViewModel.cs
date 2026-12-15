using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Safety;
using Mop.Core.Startup;

namespace Mop.App.ViewModels;

public sealed partial class StartupEntry : ObservableObject
{
    private readonly StartupViewModel _owner;
    private bool _reverting;

    public StartupEntry(StartupItem item, StartupViewModel owner)
    {
        Item = item;
        _owner = owner;
        _enabled = item.Enabled;
        Safety = SafetyClassifier.ForStartup(item);
    }

    public StartupItem Item { get; private set; }
    public string Name => Item.Name;
    public string Details => string.Join("   ", new[] { Item.Publisher, Loc.T($"startup.source.{Item.Source}") }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Command => Item.Command;
    public bool RequiresAdmin => Item.RequiresAdmin;
    public bool CanReveal => Item.FilePath is not null;
    public bool IsTask => Item.Source == StartupSource.ScheduledTask;
    public SafetyRating Safety { get; }
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    private bool _enabled;

    /// <summary>Anahtar değişince uygulanır; başarısız olursa (ör. UAC reddi) eski haline döner.</summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;
            _enabled = value;
            OnPropertyChanged();
            if (!_reverting)
                _ = ApplyAsync(value);
        }
    }

    private async Task ApplyAsync(bool value)
    {
        if (await _owner.ApplyAsync(this, value))
        {
            Item = Item with { Enabled = value };
            return;
        }
        _reverting = true;
        Enabled = !value;
        _reverting = false;
    }
}

/// <summary>Sağ tık menüsü öğesi; anahtar değişince uygulanır, başarısızsa geri döner.</summary>
public sealed partial class ContextMenuEntry(ContextMenuItem item, Func<ContextMenuItem, bool, Task<bool>> apply) : ObservableObject
{
    private bool _reverting;
    private bool _enabled = item.Enabled;

    public ContextMenuItem Item { get; private set; } = item;
    public string Name => Item.Name;
    public string Details => $"{Loc.T($"startup.menu.scope.{Item.Scope}")}   {Item.Target}";
    public SafetyRating Safety { get; } = SafetyClassifier.ForContextMenu(item);
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
                return;
            _enabled = value;
            OnPropertyChanged();
            if (!_reverting)
                _ = ApplyAsync(value);
        }
    }

    private async Task ApplyAsync(bool value)
    {
        if (await apply(Item, value))
        {
            Item = Item with { Enabled = value };
            return;
        }
        _reverting = true;
        Enabled = !value;
        _reverting = false;
    }
}

public sealed partial class StartupViewModel : PageViewModel
{
    private readonly IStartupManager _manager;
    private readonly IContextMenuManager _menu;
    private readonly IUserShortcuts _shortcuts;

    [ObservableProperty]
    public partial IReadOnlyList<ContextMenuEntry> MenuItems { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<UserShortcut> Shortcuts { get; private set; } = [];

    [ObservableProperty]
    public partial string? NewShortcutName { get; set; }

    [ObservableProperty]
    public partial string? NewShortcutTarget { get; set; }

    /// <summary>0: Çalıştır komutu, 1: masaüstü menüsü.</summary>
    [ObservableProperty]
    public partial int NewShortcutKind { get; set; }

    [RelayCommand]
    private void AddShortcut()
    {
        var shortcut = new UserShortcut(NewShortcutName?.Trim() ?? "", NewShortcutTarget ?? "", IsRunCommand: NewShortcutKind == 0);
        if (_shortcuts.Add(shortcut))
        {
            Status = Loc.T(shortcut.IsRunCommand ? "startup.shortcut.added.run" : "startup.shortcut.added.menu", shortcut.Name);
            NewShortcutName = null;
            NewShortcutTarget = null;
            Shortcuts = _shortcuts.List();
            if (!shortcut.IsRunCommand)
                MenuItems = _menu.List().Select(i => new ContextMenuEntry(i, ApplyMenuAsync)).ToList();
        }
        else
        {
            Status = Loc.T("startup.shortcut.invalid");
        }
    }

    [RelayCommand]
    private void RemoveShortcut(UserShortcut shortcut)
    {
        if (_shortcuts.Remove(shortcut))
            Shortcuts = _shortcuts.List();
    }

    private async Task<bool> ApplyMenuAsync(ContextMenuItem item, bool enabled)
    {
        var ok = await _menu.SetEnabledAsync(item, enabled);
        Status = ok
            ? Loc.T(enabled ? "startup.enabled" : "startup.disabled", item.Name) + (item.IsHandler ? " " + Loc.T("startup.menu.restart") : "")
            : Loc.T("startup.failed", item.Name);
        return ok;
    }

    public StartupViewModel(IStartupManager manager, IContextMenuManager menu, IUserShortcuts shortcuts) : base("startup", "\uE7E8")
    {
        _manager = manager;
        _menu = menu;
        _shortcuts = shortcuts;
        _ = RefreshAsync();
    }

    [ObservableProperty]
    public partial IReadOnlyList<StartupEntry> Programs { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<StartupEntry> Tasks { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        Status = Loc.T("startup.loading");
        try
        {
            var items = await Task.Run(_manager.List);
            Programs = items.Where(i => i.Source != StartupSource.ScheduledTask).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => new StartupEntry(i, this)).ToList();
            Tasks = items.Where(i => i.Source == StartupSource.ScheduledTask).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => new StartupEntry(i, this)).ToList();
            var menu = await Task.Run(_menu.List);
            MenuItems = menu.OrderBy(i => i.Scope).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => new ContextMenuEntry(i, ApplyMenuAsync)).ToList();
            Shortcuts = _shortcuts.List();
            Status = Loc.T("startup.count", ByteSize.Count(Programs.Count(p => p.Enabled)), ByteSize.Count(Programs.Count));
        }
        catch (Exception ex)
        {
            Log.Error("Listing startup items failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    internal async Task<bool> ApplyAsync(StartupEntry entry, bool enabled)
    {
        var ok = await _manager.SetEnabledAsync(entry.Item, enabled);
        Status = ok
            ? Loc.T(enabled ? "startup.enabled" : "startup.disabled", entry.Name)
            : Loc.T("startup.failed", entry.Name);
        return ok;
    }

    [RelayCommand]
    private async Task RunTaskAsync(StartupEntry entry)
    {
        var ok = await _manager.RunTaskAsync(entry.Item, start: true);
        Status = Loc.T(ok ? "startup.task.started" : "startup.failed", entry.Name);
    }

    [RelayCommand]
    private async Task DeleteTaskAsync(StartupEntry entry)
    {
        if (await _manager.DeleteTaskAsync(entry.Item))
        {
            Tasks = Tasks.Where(t => t != entry).ToList();
            Status = Loc.T("startup.task.deleted", entry.Name);
        }
        else
        {
            Status = Loc.T("startup.failed", entry.Name);
        }
    }

    [RelayCommand]
    private void Reveal(StartupEntry entry)
    {
        if (entry.Item.FilePath is { } path)
            Services.Files.Reveal(path);
    }
}
