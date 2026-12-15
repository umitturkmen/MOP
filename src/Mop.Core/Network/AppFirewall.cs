using System.Security.Cryptography;
using System.Text;

namespace Mop.Core.Network;

public sealed record FirewallRuleInfo(string RuleName, string ProgramPath);

public interface IAppFirewall
{
    Task<IReadOnlyList<FirewallRuleInfo>> ListBlockedAsync(CancellationToken cancellationToken = default);

    /// <summary>Seçilen .exe için Windows Güvenlik Duvarı'na gelen/giden engel kuralı ekler (yönetici gerekir).</summary>
    Task<bool> BlockAppAsync(string exePath, CancellationToken cancellationToken = default);

    /// <summary>Yalnızca MOP'un eklediği bir engel kuralını kaldırır (yönetici gerekir).</summary>
    Task<bool> UnblockAppAsync(string ruleName, CancellationToken cancellationToken = default);
}

/// <summary>Uygulama güvenlik duvarı kuralları için doğrulama ve adlandırma kuralları.</summary>
public static class AppFirewallPolicy
{
    public const string RulePrefix = "MOP-Block-";

    public static bool IsValidProgramPath(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !Path.IsPathFullyQualified(exePath))
            return false;
        if (!exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return false;
        foreach (var ch in exePath)
        {
            if (char.IsControl(ch) || ch is '"' or '|' or '&' or ';')
                return false;
        }
        return true;
    }

    public static bool IsMopRuleName(string? ruleName) =>
        !string.IsNullOrWhiteSpace(ruleName)
        && ruleName.StartsWith(RulePrefix, StringComparison.Ordinal)
        && !ruleName.Any(c => char.IsControl(c) || c is '"' or '|' or '&' or ';');

    public static string BuildRuleName(string exePath)
    {
        var stem = Path.GetFileNameWithoutExtension(exePath);
        var cleanStem = new string(stem.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        if (cleanStem.Length == 0)
            cleanStem = "App";
        if (cleanStem.Length > 24)
            cleanStem = cleanStem[..24];
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(exePath.ToLowerInvariant())))[..8];
        return $"{RulePrefix}{cleanStem}-{hash}";
    }
}
