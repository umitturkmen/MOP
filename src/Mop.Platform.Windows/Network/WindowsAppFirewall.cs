using System.Diagnostics;
using System.Text.Json.Serialization;
using Mop.Core.Abstractions;
using Mop.Core.Logging;
using Mop.Core.Network;

namespace Mop.Platform.Windows.Network;

internal sealed record FirewallRuleDto(string? Name, string? Program);

[JsonSerializable(typeof(FirewallRuleDto[]))]
internal sealed partial class FirewallJsonContext : JsonSerializerContext;

/// <summary>
/// Windows Güvenlik Duvarı'nda yalnızca MOP-Block-* ön ekli uygulama internet engellerini yönetir.
/// </summary>
public sealed class WindowsAppFirewall(IElevation? elevation) : IAppFirewall
{
    public const string ElevatedCommandName = "firewall";

    public async Task<IReadOnlyList<FirewallRuleInfo>> ListBlockedAsync(CancellationToken cancellationToken = default)
    {
        const string script =
            "$rules = @(Get-NetFirewallRule -DisplayName 'MOP-Block-*' -Direction Outbound -ErrorAction SilentlyContinue); " +
            "ConvertTo-Json -Compress -InputObject @($rules | ForEach-Object { " +
            "$app = ($_ | Get-NetFirewallApplicationFilter -ErrorAction SilentlyContinue).Program; " +
            "[pscustomobject]@{ Name=$_.DisplayName; Program=[string]$app } })";
        var items = await PowerShellJson.RunAsync(script, FirewallJsonContext.Default.FirewallRuleDtoArray, cancellationToken) ?? [];
        return items
            .Where(i => AppFirewallPolicy.IsMopRuleName(i.Name))
            .Select(i => new FirewallRuleInfo(i.Name!, i.Program ?? ""))
            .DistinctBy(i => i.RuleName, StringComparer.OrdinalIgnoreCase)
            .OrderBy(i => i.RuleName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<bool> BlockAppAsync(string exePath, CancellationToken cancellationToken = default)
    {
        if (!AppFirewallPolicy.IsValidProgramPath(exePath) || !File.Exists(exePath))
            return false;

        if (elevation is null || elevation.IsElevated)
            return BlockHere(exePath);

        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, ["block", exePath], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    public async Task<bool> UnblockAppAsync(string ruleName, CancellationToken cancellationToken = default)
    {
        if (!AppFirewallPolicy.IsMopRuleName(ruleName))
            return false;

        if (elevation is null || elevation.IsElevated)
            return UnblockHere(ruleName);

        try
        {
            return await elevation.RunElevatedAsync(ElevatedCommandName, ["unblock", ruleName], cancellationToken) == ElevatedCommand.Ok;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Yetkili süreçte: yalnızca doğrulanmış .exe engellenir ve yalnızca MOP-Block-* kuralları silinir.</summary>
    public static int ApplyElevated(string action, string target)
    {
        if (action == "block" && AppFirewallPolicy.IsValidProgramPath(target) && File.Exists(target))
            return BlockHere(target) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
        if (action == "unblock" && AppFirewallPolicy.IsMopRuleName(target))
            return UnblockHere(target) ? ElevatedCommand.Ok : ElevatedCommand.Failed;
        return ElevatedCommand.Failed;
    }

    private static bool BlockHere(string exePath)
    {
        var full = Path.GetFullPath(exePath);
        var name = AppFirewallPolicy.BuildRuleName(full);
        // Önce aynı adla eski kural varsa temizle, sonra giden + gelen engel ekle.
        RunNetsh(["advfirewall", "firewall", "delete", "rule", $"name={name}"]);
        var outOk = RunNetsh(["advfirewall", "firewall", "add", "rule", $"name={name}", "dir=out", "action=block", $"program={full}", "enable=yes"]);
        var inOk = RunNetsh(["advfirewall", "firewall", "add", "rule", $"name={name}", "dir=in", "action=block", $"program={full}", "enable=yes"]);
        Log.Info($"Firewall block '{name}' ({full}): out={outOk}, in={inOk}.");
        return outOk && inOk;
    }

    private static bool UnblockHere(string ruleName)
    {
        var ok = RunNetsh(["advfirewall", "firewall", "delete", "rule", $"name={ruleName}"]);
        Log.Info($"Firewall unblock '{ruleName}': {ok}.");
        return ok;
    }

    private static bool RunNetsh(string[] args)
    {
        var psi = new ProcessStartInfo("netsh.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi);
            if (p is null)
                return false;
            p.WaitForExit(15_000);
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }
}
