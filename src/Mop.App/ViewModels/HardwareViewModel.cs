using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mop.Core.Formatting;
using Mop.Core.Hardware;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.SystemTools;

namespace Mop.App.ViewModels;

public sealed record PathRow(string Value, bool Exists, bool IsDuplicate);

public sealed record DiskActivityRow(string Name, string PidText, string ReadRate, string WriteRate);

public sealed record SensorRow(string KindText, string Name, string ValueText);

public sealed record InfoRow(string Label, string Value);

public sealed record DiskRow(string Name, string Details, string Health, bool IsHealthy);

public sealed record DiskHealthRow(string Name, IReadOnlyList<InfoRow> Rows);

public sealed record CompatibilityRow(string Label, string Value, bool IsPass);

public sealed partial class HardwareViewModel : PageViewModel
{
    private readonly IHardwareInfo _hardware;
    private readonly IPathManager _pathManager;
    private readonly IDiskActivityMonitor _diskActivity;
    private readonly ILiveSensorReader _sensors;
    private CancellationTokenSource? _ioCts;
    private CancellationTokenSource? _sensorCts;
    private HardwareSummary? _summary;
    private IReadOnlyList<DiskHealth>? _health;

    public HardwareViewModel(IHardwareInfo hardware, IPathManager pathManager, IDiskActivityMonitor diskActivity, ILiveSensorReader sensors) : base("hardware", "\uE7F8")
    {
        _hardware = hardware;
        _pathManager = pathManager;
        _diskActivity = diskActivity;
        _sensors = sensors;
        SelectedPathScope = PathScopes[0];
        ReloadPath();
        _ = LoadAsync();
    }

    [ObservableProperty]
    public partial IReadOnlyList<InfoRow> SystemRows { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DiskRow> Disks { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<DiskHealthRow> Health { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasBattery { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<CompatibilityRow> Compatibility { get; private set; } = [];

    [ObservableProperty]
    public partial string? CompatibilityVerdict { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(ReadHealthCommand), nameof(BatteryReportCommand))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [ObservableProperty]
    public partial string? Status { get; private set; }

    private async Task LoadAsync()
    {
        IsBusy = true;
        Status = Loc.T("hardware.loading");
        try
        {
            _summary = await _hardware.GetSummaryAsync();
            if (_summary is not { } s)
            {
                Status = Loc.T("hardware.failed");
                return;
            }
            var rows = new List<InfoRow>
            {
                new(Loc.T("hardware.cpu"), $"{s.Cpu}"),
                new(Loc.T("hardware.cores"), Loc.T("hardware.cores.value", s.Cores, s.Threads, (s.MaxClockMhz / 1000.0).ToString("N1", ByteSize.Culture))),
                new(Loc.T("hardware.ram"), Loc.T("hardware.ram.value", ByteSize.Format(s.RamBytes), ByteSize.Format(s.FreeRamBytes))),
            };
            rows.AddRange(s.Gpus.Select(g => new InfoRow(Loc.T("hardware.gpu"), g.DriverVersion is null ? g.Name : Loc.T("hardware.gpu.value", g.Name, g.DriverVersion))));
            if (s.Board is not null)
                rows.Add(new(Loc.T("hardware.board"), s.Board));
            if (s.Bios is not null)
                rows.Add(new(Loc.T("hardware.bios"), s.Bios));
            if (s.BootTime is { } boot)
                rows.Add(new(Loc.T("hardware.uptime"), Uptime(DateTime.Now - boot.ToLocalTime())));
            rows.AddRange(s.Batteries.Select(b => new InfoRow(Loc.T("hardware.battery"), b.ChargePercent is { } p ? $"%{p}" : b.Name)));
            SystemRows = rows;
            HasBattery = s.Batteries.Count > 0;

            Disks = s.Disks.Select(d => new DiskRow(
                d.Name,
                string.Join("   ", new[] { d.MediaType is "SSD" or "HDD" ? d.MediaType : null, d.BusType, ByteSize.Format(d.SizeBytes) }.Where(x => !string.IsNullOrEmpty(x))),
                Loc.TryT($"hardware.health.{d.Health}") ?? d.Health ?? "?",
                d.Health == "Healthy")).ToList();
            await LoadCompatibilityAsync(s);
            Status = null;
        }
        catch (Exception ex)
        {
            Log.Error("Reading hardware failed.", ex);
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadCompatibilityAsync(HardwareSummary summary)
    {
        var checks = Win11Compatibility.Evaluate(await _hardware.GetCompatibilityInputAsync(summary));
        Compatibility = checks.Select(c => new CompatibilityRow(
            Loc.T($"hardware.win11.{c.Id}"),
            Loc.T($"hardware.win11.{c.Result.ToString().ToLowerInvariant()}") + (c.Value is { Length: > 0 } v && c.Id != "cpu" ? $" ({v})" : ""),
            c.Result == CheckResult.Pass)).ToList();
        CompatibilityVerdict = checks.Any(c => c.Result == CheckResult.Fail) ? Loc.T("hardware.win11.verdict.fail")
            : checks.Any(c => c.Result == CheckResult.Unknown) ? Loc.T("hardware.win11.verdict.unknown")
            : Loc.T("hardware.win11.verdict.pass");
    }

    private static string Uptime(TimeSpan span) =>
        span.TotalDays >= 1 ? Loc.T("hardware.uptime.days", (int)span.TotalDays, span.Hours) : Loc.T("hardware.uptime.hours", span.Hours, span.Minutes);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ReadHealthAsync()
    {
        IsBusy = true;
        Status = Loc.T("hardware.health.reading");
        try
        {
            _health = await _hardware.GetDiskHealthAsync();
            if (_health is null)
            {
                Status = Loc.T("hardware.health.failed");
                return;
            }
            Health = _health.Select(h => new DiskHealthRow(h.Name, HealthRows(h))).ToList();
            Status = null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static IReadOnlyList<InfoRow> HealthRows(DiskHealth h)
    {
        var rows = new List<InfoRow>();
        if (h.Temperature is > 0 and var t)
            rows.Add(new(Loc.T("hardware.smart.temp"), h.TemperatureMax is > 0 and var max ? Loc.T("hardware.smart.temp.value", t, max) : $"{t} °C"));
        if (h.WearPercent is { } wear)
            rows.Add(new(Loc.T("hardware.smart.life"), $"%{100 - wear}"));
        if (h.PowerOnHours is { } hours)
            rows.Add(new(Loc.T("hardware.smart.hours"), Loc.T("hardware.smart.hours.value", ByteSize.Count(hours), ByteSize.Count(hours / 24))));
        if (h.ReadErrors is not null || h.WriteErrors is not null)
            rows.Add(new(Loc.T("hardware.smart.errors"), Loc.T("hardware.smart.errors.value", ByteSize.Count(h.ReadErrors ?? 0), ByteSize.Count(h.WriteErrors ?? 0))));
        if (h.StartStopCycles is { } cycles)
            rows.Add(new(Loc.T("hardware.smart.cycles"), ByteSize.Count(cycles)));
        if (rows.Count == 0)
            rows.Add(new(Loc.T("hardware.smart.none"), ""));
        return rows;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task BatteryReportAsync()
    {
        IsBusy = true;
        try
        {
            var path = await _hardware.CreateBatteryReportAsync();
            if (path is null)
                Status = Loc.T("hardware.battery.failed");
            else
                Services.OpenWithShell(path);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Destek isterken paylaşılabilecek düz metin rapor.</summary>
    public string BuildReport()
    {
        var text = new StringBuilder();
        text.AppendLine($"MOP: {Loc.T("hardware.report.title")} ({DateTime.Now.ToString("g", CultureInfo.CurrentCulture)})");
        text.AppendLine();
        foreach (var row in SystemRows)
            text.AppendLine($"{row.Label}: {row.Value}");
        text.AppendLine();
        foreach (var disk in Disks)
            text.AppendLine($"{disk.Name}: {disk.Details}, {disk.Health}");
        foreach (var disk in Health)
        {
            text.AppendLine();
            text.AppendLine(disk.Name);
            foreach (var row in disk.Rows)
                text.AppendLine($"  {row.Label}: {row.Value}");
        }
        return text.ToString();
    }

    // --- PATH düzenleyici ---

    public IReadOnlyList<Choice<PathScope>> PathScopes { get; } =
    [
        new(PathScope.User, Loc.T("path.scope.user")),
        new(PathScope.System, Loc.T("path.scope.system")),
    ];

    [ObservableProperty]
    public partial Choice<PathScope> SelectedPathScope { get; set; }

    public ObservableCollection<PathRow> PathEntries { get; } = [];

    [ObservableProperty]
    public partial string NewPathEntry { get; set; } = "";

    [ObservableProperty]
    public partial string? PathStatus { get; private set; }

    partial void OnSelectedPathScopeChanged(Choice<PathScope> value) => ReloadPath();

    [RelayCommand]
    private void ReloadPath()
    {
        RefreshPathRows(_pathManager.Load(SelectedPathScope.Value).Select(e => e.Value));
        PathStatus = null;
    }

    private void RefreshPathRows(IEnumerable<string> rawEntries)
    {
        var parsed = PathEditor.Parse(PathEditor.Format(rawEntries));
        PathEntries.Clear();
        foreach (var entry in parsed)
            PathEntries.Add(new PathRow(entry.Value, entry.Exists, entry.IsDuplicate));
    }

    [RelayCommand]
    private void AddPathEntry()
    {
        var value = NewPathEntry.Trim();
        if (!PathEditor.IsValidEntry(value))
        {
            PathStatus = Loc.T("path.invalid");
            return;
        }
        var list = PathEntries.Select(e => e.Value).Append(value).ToList();
        RefreshPathRows(list);
        NewPathEntry = "";
        PathStatus = null;
    }

    [RelayCommand]
    private void MovePathUp(PathRow row)
    {
        var idx = PathEntries.IndexOf(row);
        if (idx <= 0)
            return;
        RefreshPathRows(PathEditor.Move(PathEntries.Select(e => e.Value).ToList(), idx, -1));
    }

    [RelayCommand]
    private void MovePathDown(PathRow row)
    {
        var idx = PathEntries.IndexOf(row);
        if (idx < 0 || idx >= PathEntries.Count - 1)
            return;
        RefreshPathRows(PathEditor.Move(PathEntries.Select(e => e.Value).ToList(), idx, 1));
    }

    [RelayCommand]
    private void RemovePathEntry(PathRow row)
    {
        var list = PathEntries.ToList();
        list.Remove(row);
        RefreshPathRows(list.Select(e => e.Value));
    }

    [RelayCommand]
    private void RemoveMissingPaths()
    {
        var parsed = PathEditor.Parse(PathEditor.Format(PathEntries.Select(e => e.Value)));
        RefreshPathRows(PathEditor.RemoveMissing(parsed));
    }

    [RelayCommand]
    private void RemoveDuplicatePaths()
    {
        var parsed = PathEditor.Parse(PathEditor.Format(PathEntries.Select(e => e.Value)));
        RefreshPathRows(PathEditor.RemoveDuplicates(parsed));
    }

    [RelayCommand]
    private async Task SavePathAsync()
    {
        PathStatus = null;
        var ok = await _pathManager.SaveAsync(SelectedPathScope.Value, PathEntries.Select(e => e.Value).ToList());
        PathStatus = ok ? Loc.T("path.saved") : Loc.T("path.failed");
        if (ok)
            RefreshPathRows(_pathManager.Load(SelectedPathScope.Value).Select(e => e.Value));
    }

    // --- Canlı disk etkinliği ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IoToggleText))]
    public partial bool IsMonitoringIo { get; private set; }

    public string IoToggleText => IsMonitoringIo ? Loc.T("hardware.io.stop") : Loc.T("hardware.io.start");

    [ObservableProperty]
    public partial IReadOnlyList<DiskActivityRow> DiskActivities { get; private set; } = [];

    [ObservableProperty]
    public partial string? IoStatus { get; private set; }

    [RelayCommand]
    private void ToggleDiskActivity()
    {
        if (IsMonitoringIo)
        {
            _ioCts?.Cancel();
            _ioCts?.Dispose();
            _ioCts = null;
            IsMonitoringIo = false;
            return;
        }

        _ioCts = new CancellationTokenSource();
        IsMonitoringIo = true;
        IoStatus = null;
        _ = MonitorDiskActivityAsync(_ioCts.Token);
    }

    private async Task MonitorDiskActivityAsync(CancellationToken ct)
    {
        try
        {
            var prev = await Task.Run(_diskActivity.CaptureSnapshot, ct);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(1000, ct);
                var elapsed = sw.Elapsed.TotalSeconds;
                sw.Restart();
                var curr = await Task.Run(_diskActivity.CaptureSnapshot, ct);
                var rates = DiskActivityTracker.ComputeRates(prev, curr, elapsed, topCount: 15);
                prev = curr;
                DiskActivities = rates.Select(r => new DiskActivityRow(
                    r.Name,
                    $"PID {r.Pid}",
                    Loc.T("hardware.io.read", ByteSize.Format((long)r.ReadBytesPerSec)),
                    Loc.T("hardware.io.write", ByteSize.Format((long)r.WriteBytesPerSec)))).ToList();
                IoStatus = DiskActivities.Count == 0 ? Loc.T("hardware.io.idle") : null;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsMonitoringIo = false;
        }
    }

    // --- Canlı sensörler (sıcaklık, fan, voltaj) ---

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SensorToggleText))]
    public partial bool IsMonitoringSensors { get; private set; }

    public string SensorToggleText => IsMonitoringSensors ? Loc.T("hardware.sensors.stop") : Loc.T("hardware.sensors.start");

    [ObservableProperty]
    public partial IReadOnlyList<SensorRow> LiveSensors { get; private set; } = [];

    [ObservableProperty]
    public partial string? SensorStatus { get; private set; }

    [RelayCommand]
    private void ToggleSensors()
    {
        if (IsMonitoringSensors)
        {
            _sensorCts?.Cancel();
            _sensorCts?.Dispose();
            _sensorCts = null;
            IsMonitoringSensors = false;
            return;
        }

        _sensorCts = new CancellationTokenSource();
        IsMonitoringSensors = true;
        SensorStatus = null;
        _ = MonitorSensorsAsync(_sensorCts.Token);
    }

    private async Task MonitorSensorsAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var readings = await _sensors.ReadAsync(ct);
                LiveSensors = readings.Select(r => new SensorRow(
                    Loc.T($"hardware.sensors.kind.{r.Kind}"),
                    r.Name,
                    r.Formatted)).ToList();
                SensorStatus = LiveSensors.Count == 0 ? Loc.T("hardware.sensors.none") : null;
                await Task.Delay(2000, ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            IsMonitoringSensors = false;
        }
    }
}
