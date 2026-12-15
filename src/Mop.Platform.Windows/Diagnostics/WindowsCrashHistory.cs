using System.Globalization;
using System.Text.Json.Serialization;
using Mop.Core.Diagnostics;

namespace Mop.Platform.Windows.Diagnostics;

internal sealed record EventDto(string Time, int Id, string Provider, string? P0, string? P3);

[JsonSerializable(typeof(EventDto[]))]
internal sealed partial class CrashJsonContext : JsonSerializerContext;

/// <summary>Olay günlüğünden mavi ekranlar, beklenmedik kapanmalar ve program çökmeleri (yetki istemez).</summary>
public sealed class WindowsCrashHistory : ICrashHistory
{
    public async Task<CrashHistory?> ReadAsync(int days, CancellationToken cancellationToken = default)
    {
        var script =
            $"$since=(Get-Date).AddDays(-{days}); " +
            "$s=@(Get-WinEvent -FilterHashtable @{LogName='System'; Id=41,1001; StartTime=$since} -ErrorAction SilentlyContinue | " +
            "Where-Object { $_.ProviderName -in 'Microsoft-Windows-Kernel-Power','Microsoft-Windows-WER-SystemErrorReporting' }); " +
            // 1000 kimliğini başka programlar da kullanır: sadece "Application Error" kaynağı gerçek çökmedir.
            "$a=@(Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='Application Error'; Id=1000; StartTime=$since} -ErrorAction SilentlyContinue); " +
            "ConvertTo-Json -Compress -InputObject @(@($s) + @($a) | ForEach-Object { [pscustomobject]@{ Time=$_.TimeCreated.ToString('o'); Id=$_.Id; " +
            "Provider=$_.ProviderName; P0=[string]$_.Properties[0].Value; P3=[string]$_.Properties[3].Value } })";
        var events = await PowerShellJson.RunAsync(script, CrashJsonContext.Default.EventDtoArray, cancellationToken);
        if (events is null)
            return null;

        var system = new List<CrashEvent>();
        var apps = new List<(string App, DateTime Time, string? Module)>();
        foreach (var e in events)
        {
            if (!DateTime.TryParse(e.Time, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time))
                continue;
            time = time.ToLocalTime();
            switch (e.Provider)
            {
                case "Microsoft-Windows-WER-SystemErrorReporting":
                    system.Add(new CrashEvent(time, CrashKind.BlueScreen, BugCheck.Normalize(e.P0)));
                    break;
                case "Microsoft-Windows-Kernel-Power":
                    // Kodlu 41 olayı aynı mavi ekranın ikinci kaydıdır; kodsuz olan elektrik/zorla kapatmadır.
                    if (BugCheck.Normalize(e.P0) is null)
                        system.Add(new CrashEvent(time, CrashKind.UnexpectedShutdown, null));
                    break;
                case "Application Error" when !string.IsNullOrWhiteSpace(e.P0):
                    apps.Add((e.P0!, time, string.IsNullOrWhiteSpace(e.P3) ? null : e.P3));
                    break;
            }
        }

        var appCrashes = apps
            .GroupBy(a => a.App, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AppCrash(g.Key, g.Count(), g.Max(x => x.Time),
                g.GroupBy(x => x.Module).OrderByDescending(m => m.Count()).First().Key))
            .OrderByDescending(a => a.Count)
            .ToList();
        return new CrashHistory(system.OrderByDescending(c => c.Time).ToList(), appCrashes);
    }
}
