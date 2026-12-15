using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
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
    }

    public StartupItem Item { get; private set; }
    public string Name => Item.Name;
    public string Details => string.Join("   ", new[] { Item.Publisher, Loc.T($"startup.source.{Item.Source}") }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Command => Item.Command;
    public bool RequiresAdmin => Item.RequiresAdmin;
    public bool CanReveal => Item.FilePath is not null;
    public bool IsTask => Item.Source == StartupSource.ScheduledTask;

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

public sealed partial class StartupViewModel : PageViewModel
{
    private readonly IStartupManager _manager;

    public StartupViewModel(IStartupManager manager) : base("startup", "\uE7E8")
    {
        _manager = manager;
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
