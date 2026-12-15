using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Diagnostics;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Repair;
using Mop.Core.Safety;

namespace Mop.App.ViewModels;

public sealed partial class RepairTaskItem(RepairTask task, RepairViewModel owner)
{
    public RepairTask Task { get; } = task;
    public string Title { get; } = Loc.T($"repair.task.{task.Id}");
    public string Description { get; } = Loc.T($"repair.task.{task.Id}.desc");
    public bool RequiresAdmin => Task.RequiresAdmin;
    public bool NeedsRestart => Task.NeedsRestart;
    public SafetyRating Safety { get; } = SafetyClassifier.ForRepair(task);
    public SafetyLevel SafetyLevel => Safety.Level;
    public string SafetyReason => Safety.Reason;
    public IRelayCommand RunCommand => owner.RunTaskCommand;
}

public sealed class RepairGroup(RepairCategory category, IReadOnlyList<RepairTaskItem> tasks)
{
    public string Title { get; } = Loc.T($"repair.cat.{category}");
    public IReadOnlyList<RepairTaskItem> Tasks { get; } = tasks;
}

public sealed partial class TweakItem(TweakCheck check) : ObservableObject
{
    public TweakCheck Check { get; } = check;
    public string Title { get; } = Loc.T($"repair.tweak.{check.Id}");
    public string Description { get; } = Loc.T($"repair.tweak.{check.Id}.desc");
    public SafetyLevel SafetyLevel => SafetyLevel.Safe;
    public string SafetyReason => Loc.T("safety.repair.safe", Title);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText), nameof(IsChanged))]
    public partial TweakState? State { get; set; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    public bool IsChanged => State == TweakState.Changed;
    public string StateText => State is { } state ? Loc.T($"repair.state.{state}") : "";
}

public sealed record CrashRow(string When, string Title, string Explanation);

public sealed record AppCrashRow(string App, string Details);

public sealed partial class RepairViewModel : PageViewModel
{
    private const int MaxOutputLines = 400;
    private const int CrashDays = 90;
    private readonly RepairService _service;
    private readonly ICrashHistory _crashes;

    public RepairViewModel(RepairService service, ICrashHistory crashes) : base("repair", "\uE90F")
    {
        _service = service;
        _crashes = crashes;
        Groups = service.Platform.Tasks.Where(t => !t.Hidden)
            .GroupBy(t => t.Category)
            .OrderBy(g => g.Key)
            .Select(g => new RepairGroup(g.Key, g.Select(t => new RepairTaskItem(t, this)).ToList()))
            .ToList();
        Tweaks = service.Platform.TweakChecks.Select(c => new TweakItem(c)).ToList();
    }

    public IReadOnlyList<RepairGroup> Groups { get; }
    public IReadOnlyList<TweakItem> Tweaks { get; }
    public ObservableCollection<string> Output { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RunTaskCommand), nameof(CheckTweaksCommand), nameof(FixTweaksCommand), nameof(AnalyzeCrashesCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    [ObservableProperty]
    public partial string? TweakStatus { get; private set; }

    [ObservableProperty]
    public partial bool HasOutput { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FixTweaksCommand))]
    public partial bool TweaksChecked { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CrashRow> Crashes { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<AppCrashRow> AppCrashes { get; private set; } = [];

    [ObservableProperty]
    public partial string? CrashStatus { get; private set; }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task AnalyzeCrashesAsync()
    {
        IsBusy = true;
        CrashStatus = Loc.T("crash.reading");
        try
        {
            var history = await _crashes.ReadAsync(CrashDays);
            if (history is null)
            {
                CrashStatus = Loc.T("crash.failed");
                return;
            }
            Crashes = history.SystemCrashes.Take(30).Select(c => new CrashRow(
                c.Time.ToString("g", ByteSize.Culture),
                c.Kind == CrashKind.BlueScreen ? Loc.T("crash.bluescreen", c.Code ?? "?") : Loc.T("crash.shutdown"),
                c.Kind == CrashKind.BlueScreen ? Loc.T(BugCheck.ExplanationKey(c.Code)) : Loc.T("crash.shutdown.desc"))).ToList();
            AppCrashes = history.AppCrashes.Take(15).Select(a => new AppCrashRow(a.App,
                Loc.T("crash.app.details", ByteSize.Count(a.Count), a.Last.ToString("g", ByteSize.Culture))
                + (a.Module is null || a.Module.Equals(a.App, StringComparison.OrdinalIgnoreCase) ? "" : "   " + Loc.T("crash.app.module", a.Module)))).ToList();
            var blue = history.SystemCrashes.Count(c => c.Kind == CrashKind.BlueScreen);
            var shutdowns = history.SystemCrashes.Count - blue;
            CrashStatus = history.SystemCrashes.Count == 0 && history.AppCrashes.Count == 0
                ? Loc.T("crash.none", CrashDays)
                : Loc.T("crash.summary", CrashDays, ByteSize.Count(blue), ByteSize.Count(shutdowns), ByteSize.Count(history.AppCrashes.Sum(a => a.Count)));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RunTaskAsync(RepairTaskItem item)
    {
        var request = new RepairRequest { TaskIds = [item.Task.Id] };
        await RunAsync(item.Title, request, item.NeedsRestart);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task CheckTweaksAsync()
    {
        IsBusy = true;
        TweakStatus = Loc.T("repair.tweaks.checking");
        try
        {
            var states = await System.Threading.Tasks.Task.Run(() => Tweaks.Select(t => t.Check.Detect()).ToList());
            for (var i = 0; i < Tweaks.Count; i++)
            {
                Tweaks[i].State = states[i];
                Tweaks[i].IsChecked = states[i] == TweakState.Changed;
            }
            var changed = states.Count(s => s == TweakState.Changed);
            var parts = new List<string> { changed == 0 ? Loc.T("repair.tweaks.none") : Loc.T("repair.tweaks.found", ByteSize.Count(changed)) };
            if (states.Contains(TweakState.Unknown))
                parts.Add(Loc.T("repair.tweaks.unknown"));
            TweakStatus = string.Join(" ", parts);
            TweaksChecked = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanFixTweaks() => IsIdle && TweaksChecked;

    [RelayCommand(CanExecute = nameof(CanFixTweaks))]
    private async Task FixTweaksAsync()
    {
        var selected = Tweaks.Where(t => t.IsChecked).ToList();
        if (selected.Count == 0)
            return;
        var request = new RepairRequest { TweakIds = selected.Select(t => t.Check.Id).ToList(), CreateRestorePoint = true };
        await RunAsync(Loc.T("repair.tweaks.name"), request, selected.Any(t => t.Check.NeedsRestart));
        await CheckTweaksAsync();
    }

    private async Task RunAsync(string title, RepairRequest request, bool needsRestart)
    {
        IsBusy = true;
        Output.Clear();
        HasOutput = true;
        Status = Loc.T("repair.running", title);
        try
        {
            var outcome = await _service.RunAsync(request, line => Dispatcher.UIThread.Post(() => Append(line)));
            Status = outcome switch
            {
                RepairOutcome.Succeeded => Loc.T("repair.done.ok", title) + (needsRestart ? " " + Loc.T("repair.done.restart") : ""),
                RepairOutcome.Declined => Loc.T("repair.done.declined", title),
                _ => Loc.T("repair.done.failed", title),
            };
        }
        catch (Exception ex)
        {
            Log.Error($"Repair '{title}' failed.", ex);
            Status = Loc.T("repair.done.failed", title);
            Append(ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>İlerleme satırları (DISM'in [====  45%] çubuğu gibi) yeni satır açmaz, öncekinin yerine geçer.</summary>
    private void Append(string line)
    {
        if (Output.Count > 0 && line.Contains('%') && Output[^1].Contains('%') && Shape(line) == Shape(Output[^1]))
            Output[^1] = line;
        else
            Output.Add(line);
        while (Output.Count > MaxOutputLines)
            Output.RemoveAt(0);
    }

    private static string Shape(string line) => ProgressNoise().Replace(line, "");

    [GeneratedRegex(@"[\d=.,\s]")]
    private static partial Regex ProgressNoise();
}
