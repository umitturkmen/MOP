using System.Text.Json.Serialization;
using Mop.Core.Features;
using Mop.Core.Repair;

namespace Mop.Platform.Windows.Features;

/// <summary>
/// winutil ve Win11Debloat'ın açıp kapattığı Windows bileşenleri. Durum yönetici yetkisi
/// istemeden WMI'dan okunur; değişiklik DISM ile, onarım altyapısının yetkili sürecinde yapılır.
/// </summary>
public sealed class WindowsFeatures : IFeatureInventory
{
    public static IReadOnlyList<WindowsFeature> All { get; } =
    [
        new("wsl", ["Microsoft-Windows-Subsystem-Linux", "VirtualMachinePlatform"], []),
        new("sandbox", ["Containers-DisposableClientVM"], []),
        new("hyperv", ["Microsoft-Hyper-V-All"], []),
        new("hypervisor_platform", ["HypervisorPlatform"], []),
        new("netfx3", ["NetFx3"], []),
        new("directplay", ["LegacyComponents", "DirectPlay"], []),
        new("wmp", ["WindowsMediaPlayer"], []),
        new("nfs", ["ServicesForNFS-ClientOnly", "ClientForNFS-Infrastructure"], ["NFS-Administration"]),
        new("print_to_pdf", ["Printing-PrintToPDFServices-Features"], []),
        new("telnet", ["TelnetClient"], []),
        new("tftp", ["TFTP"], []),
        new("smb1", ["SMB1Protocol"], [], RecommendOff: true),
        new("powershell2", ["MicrosoftWindowsPowerShellV2Root"], ["MicrosoftWindowsPowerShellV2"], RecommendOff: true),
        new("recall", ["Recall"], [], RecommendOff: true),
    ];

    public IReadOnlyList<WindowsFeature> Catalog => All;

    /// <summary>Her özellik için açma ve kapatma görevi; Onarım sayfasında görünmezler.</summary>
    public static IEnumerable<RepairTask> Tasks() => All.SelectMany(f => new[] { Task(f, enable: true), Task(f, enable: false) });

    private static RepairTask Task(WindowsFeature feature, bool enable)
    {
        var steps = feature.Names.Select(n => Dism(n, enable, optional: false))
            .Concat(feature.Extras.Select(n => Dism(n, enable, optional: true)))
            .ToList();
        // Kapatırken ters sırada: önce ek bileşenler, sonra ana bileşen.
        if (!enable)
            steps.Reverse();
        return new RepairTask(WindowsFeature.TaskId(feature.Id, enable), RepairCategory.System, steps, NeedsRestart: true, Hidden: true);
    }

    private static RepairStep Dism(string name, bool enable, bool optional) =>
        new(@"%SystemRoot%\System32\Dism.exe",
            enable
                ? ["/Online", "/Enable-Feature", $"/FeatureName:{name}", "/All", "/NoRestart"]
                : ["/Online", "/Disable-Feature", $"/FeatureName:{name}", "/NoRestart"],
            ContinueOnError: optional);

    public async Task<IReadOnlyDictionary<string, int>?> ReadStatesAsync(CancellationToken cancellationToken = default)
    {
        var names = string.Join(',', All.SelectMany(f => f.Names.Concat(f.Extras)).Select(PowerShellJson.Quote));
        var rows = await PowerShellJson.RunAsync(
            $"@(Get-CimInstance -ClassName Win32_OptionalFeature | Where-Object Name -in @({names}) | Select-Object Name, InstallState) | ConvertTo-Json -Compress",
            FeatureJsonContext.Default.FeatureRowArray, cancellationToken);
        return rows?.ToDictionary(r => r.Name, r => r.InstallState, StringComparer.OrdinalIgnoreCase);
    }
}

internal sealed record FeatureRow(string Name, int InstallState);

[JsonSerializable(typeof(FeatureRow[]))]
internal sealed partial class FeatureJsonContext : JsonSerializerContext;
