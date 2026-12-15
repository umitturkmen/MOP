using System.Runtime.InteropServices;
using Mop.Core.Cleaning;
using Mop.Core.Formatting;
using Mop.Core.Localization;
using Mop.Core.Logging;
using Mop.Core.Repair;
using Mop.Platform.Windows;

namespace Mop.App;

/// <summary>
/// Komut satırı: MOP.exe clean | repair | schedule | help. Pencere açılmaz; çıktı çağıran konsola yazılır.
/// </summary>
internal static partial class Cli
{
    public static readonly string[] Commands = ["clean", "repair", "schedule", "help", "--help", "-h", "/?"];

    public static int Run(string[] args)
    {
        AttachConsole(-1); // Çağıran terminalin konsolu (yoksa çıktı sadece log'a gider).
        // Konsol ve PowerShell OEM kod sayfasını bekler (Türkçede 857); yoksa ğ, ş, ı bozulur.
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        var oem = System.Text.Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
        Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), oem) { AutoFlush = true });
        Console.SetError(new StreamWriter(Console.OpenStandardError(), oem) { AutoFlush = true });
        Loc.SetLanguage(Loc.Resolve(Services.Settings.Language));
        Console.WriteLine();
        try
        {
            return args[0] switch
            {
                "clean" => CleanAsync(args.Skip(1).ToHashSet(StringComparer.OrdinalIgnoreCase)).GetAwaiter().GetResult(),
                "repair" => RepairAsync(args.Skip(1).ToList()).GetAwaiter().GetResult(),
                "schedule" => Schedule(args.ElementAtOrDefault(1)),
                _ => Help(),
            };
        }
        catch (Exception ex)
        {
            Log.Error("CLI command failed.", ex);
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int Help()
    {
        Console.WriteLine(Loc.T("cli.help"));
        return 0;
    }

    /// <summary>Varsayılan (güvenli) seçimleri temizler. --dry-run sadece gösterir, --admin yetki gerekenleri de dahil eder.</summary>
    private static async Task<int> CleanAsync(HashSet<string> flags)
    {
        var dryRun = flags.Contains("--dry-run");
        var includeAdmin = flags.Contains("--admin");
        var service = Services.Cleanup;
        var options = service.Detected()
            .SelectMany(c => c.Options.Where(o => o.Risk == CleanerRisk.Safe && (includeAdmin || !o.RequiresAdmin)).Select(o => (c, o)))
            .ToList();

        var scans = await service.AnalyzeAsync(options);
        foreach (var scan in scans.Where(s => s.ItemCount > 0).OrderByDescending(s => s.Bytes))
            Console.WriteLine($"  {ByteSize.Format(scan.Bytes),10}  {Loc.TryT($"cleaner.{scan.Cleaner.Id}") ?? scan.Cleaner.Label} / {Loc.TryT($"cleaner.{scan.Cleaner.Id}.{scan.Option.Id}") ?? Loc.TryT($"option.{scan.Option.Id}") ?? scan.Option.Label}");
        var total = scans.Sum(s => s.Bytes);
        Console.WriteLine(Loc.T("cleanup.found", ByteSize.Format(total), ByteSize.Count(scans.Sum(s => s.ItemCount))));
        if (dryRun)
            return 0;

        var report = await service.CleanAsync(scans);
        Console.WriteLine(Loc.T("cleanup.done", ByteSize.Format(report.BytesFreed), ByteSize.Count(report.ItemsDeleted)));
        if (report.ItemsFailed > 0)
            Console.WriteLine(Loc.T("cleanup.done.failed", ByteSize.Count(report.ItemsFailed)));
        Log.Info($"CLI clean{(flags.Contains("--scheduled") ? " (scheduled)" : "")}: {report.BytesFreed} bytes freed.");
        return 0;
    }

    private static async Task<int> RepairAsync(List<string> ids)
    {
        var tasks = Services.Repair.Platform.Tasks;
        if (ids.Count == 0)
        {
            foreach (var task in tasks)
                Console.WriteLine($"  {task.Id,-24} {Loc.T($"repair.task.{task.Id}")}");
            return 0;
        }
        var unknown = ids.Where(id => tasks.All(t => t.Id != id)).ToList();
        if (unknown.Count > 0)
        {
            Console.Error.WriteLine(Loc.T("cli.unknown", string.Join(", ", unknown)));
            return 2;
        }
        var outcome = await Services.Repair.RunAsync(new RepairRequest { TaskIds = ids }, Console.WriteLine);
        Console.WriteLine(outcome.ToString());
        return outcome == RepairOutcome.Succeeded ? 0 : 1;
    }

    private static int Schedule(string? value)
    {
        if (!Enum.TryParse<AutoCleanFrequency>(value, ignoreCase: true, out var frequency))
        {
            Console.WriteLine(AutoCleanSchedule.Current());
            return 0;
        }
        var ok = AutoCleanSchedule.Set(frequency, Environment.ProcessPath!);
        Console.WriteLine(ok ? frequency.ToString() : Loc.T("settings.autoclean.failed"));
        return ok ? 0 : 1;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int processId);
}
