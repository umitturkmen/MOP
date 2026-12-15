using Mop.Core.Abstractions;
using Mop.Core.Localization;
using Mop.Core.Repair;
using Mop.Platform.Windows;

namespace Mop.Tests.Repair;

public class RepairRunnerTests
{
    private static RepairStep Cmd(string text, bool continueOnError = false) =>
        new("cmd.exe", ["/c", text], continueOnError);

    [Fact]
    public async Task Output_is_streamed_line_by_line()
    {
        var lines = new List<string>();
        var ok = await RepairRunner.RunAsync([Cmd("echo first&echo second")], lines.Add, TestContext.Current.CancellationToken);
        Assert.True(ok);
        Assert.Contains("first", lines);
        Assert.Contains("second", lines);
    }

    [Fact]
    public async Task A_failing_step_stops_the_task()
    {
        var lines = new List<string>();
        var ok = await RepairRunner.RunAsync([Cmd("exit 3"), Cmd("echo never")], lines.Add, TestContext.Current.CancellationToken);
        Assert.False(ok);
        Assert.DoesNotContain("never", lines);
    }

    [Fact]
    public async Task Allowed_failures_do_not_stop_the_task()
    {
        var lines = new List<string>();
        var ok = await RepairRunner.RunAsync([Cmd("exit 3", continueOnError: true), Cmd("echo after")], lines.Add, TestContext.Current.CancellationToken);
        Assert.True(ok);
        Assert.Contains("after", lines);
    }

    [Fact]
    public async Task Missing_program_fails_without_throwing()
    {
        var ok = await RepairRunner.RunAsync([new RepairStep("no-such-program-mop.exe", [])], _ => { }, TestContext.Current.CancellationToken);
        Assert.False(ok);
    }
}

public class RepairServiceTests
{
    private sealed class FakePlatform : IRepairPlatform
    {
        public IReadOnlyList<RepairTask> Tasks { get; } =
        [
            new("user_task", RepairCategory.Caches, [new RepairStep("cmd.exe", ["/c", "echo local"])], RequiresAdmin: false),
            new("admin_task", RepairCategory.System, [new RepairStep("cmd.exe", ["/c", "echo admin"])]),
        ];
        public IReadOnlyList<TweakCheck> TweakChecks { get; } = [new("t", () => TweakState.Changed, [])];
        public RepairTask RestorePoint { get; } = new("rp", RepairCategory.Security, []);
    }

    private sealed class FakeElevation : IElevation
    {
        public RepairRequest? Received { get; private set; }
        public bool IsElevated => false;

        public async Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
        {
            Received = System.Text.Json.JsonSerializer.Deserialize(File.ReadAllText(arguments[0]), RepairJsonContext.Default.RepairRequest);
            await File.AppendAllTextAsync(arguments[1], "from elevated\n", cancellationToken);
            await Task.Delay(400, cancellationToken); // Arayüz çıktıyı süreç bitmeden görebilmeli.
            return ElevatedCommand.Ok;
        }
    }

    [Fact]
    public async Task User_tasks_run_here_and_admin_tasks_go_to_the_elevated_process_by_id()
    {
        var elevation = new FakeElevation();
        var service = new RepairService(new FakePlatform(), elevation);
        var lines = new List<string>();

        var outcome = await service.RunAsync(
            new RepairRequest { TaskIds = ["user_task", "admin_task"], TweakIds = ["t"], CreateRestorePoint = true },
            lines.Add, TestContext.Current.CancellationToken);

        Assert.Equal(RepairOutcome.Succeeded, outcome);
        Assert.Contains("local", lines);
        Assert.DoesNotContain("admin", lines);
        Assert.Contains("from elevated", lines);
        Assert.Equal(["admin_task"], elevation.Received!.TaskIds);
        Assert.Equal(["t"], elevation.Received.TweakIds);
        Assert.True(elevation.Received.CreateRestorePoint);
    }
}

public class WindowsRepairPlatformTests
{
    private readonly WindowsRepairPlatform _platform = new();

    [Fact]
    public void Every_program_a_task_runs_exists_on_this_windows()
    {
        var system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var steps = _platform.Tasks.SelectMany(t => t.Steps).Concat(_platform.TweakChecks.SelectMany(c => c.Fix));
        foreach (var file in steps.Select(s => Environment.ExpandEnvironmentVariables(s.FileName)).Distinct())
        {
            var exists = Path.IsPathRooted(file)
                ? File.Exists(file)
                : File.Exists(Path.Combine(system32, file)) || File.Exists(Path.Combine(windows, file))
                  || File.Exists(Path.Combine(system32, "WindowsPowerShell", "v1.0", file));
            Assert.True(exists, $"{file} was not found");
        }
    }

    [Fact]
    public void Ids_are_unique_and_labelled_in_both_languages()
    {
        Assert.Equal(_platform.Tasks.Count, _platform.Tasks.DistinctBy(t => t.Id).Count());
        // Gizli görevler (Windows özellikleri) kendi sayfalarının metinlerini kullanır.
        var ids = _platform.Tasks.Where(t => !t.Hidden).Select(t => $"repair.task.{t.Id}")
            .Concat(_platform.TweakChecks.Select(c => $"repair.tweak.{c.Id}")).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        foreach (var language in Loc.Supported)
        {
            foreach (var id in ids)
            {
                Assert.Contains(id, Loc.Keys(language));
                Assert.Contains(id + ".desc", Loc.Keys(language));
            }
        }
    }

    [Fact]
    public void Tweak_detection_only_reads_and_never_throws()
    {
        foreach (var check in _platform.TweakChecks)
        {
            var exception = Record.Exception(() => check.Detect());
            Assert.True(exception is null, $"{check.Id}: {exception?.Message}");
        }
    }
}
