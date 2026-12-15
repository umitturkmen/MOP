namespace Mop.Core.SystemTools;

public enum UserFolderKind
{
    Desktop,
    Documents,
    Downloads,
    Pictures,
    Music,
    Videos,
}

public sealed record UserFolderInfo(UserFolderKind Kind, string CurrentPath, string DefaultPath, bool IsRelocated);

public sealed record DefaultAppInfo(string ExtensionOrProtocol, string ProgId);

public interface IUserFoldersManager
{
    IReadOnlyList<UserFolderInfo> ListFolders();

    /// <summary>Kullanıcı klasörünü yeni hedefe taşır (SHSetKnownFolderPath). Yönetici gerektirmez.</summary>
    Task<(bool Ok, string? ErrorKey)> MoveFolderAsync(UserFolderKind kind, string targetPath, bool moveFiles, CancellationToken cancellationToken = default);

    Task<bool> RestoreDefaultAsync(UserFolderKind kind, CancellationToken cancellationToken = default);

    IReadOnlyList<DefaultAppInfo> ListDefaultApps();

    void OpenDefaultAppsSettings();
}

/// <summary>Kullanıcı klasörü taşıma güvenlik doğrulamaları.</summary>
public static class UserFolderPolicy
{
    public static string? ValidateTarget(string currentPath, string targetPath, string? windowsDir = null)
    {
        if (string.IsNullOrWhiteSpace(targetPath) || !Path.IsPathFullyQualified(targetPath))
            return "folders.err.invalid";

        string fullCurrent, fullTarget;
        try
        {
            fullCurrent = Path.GetFullPath(currentPath).TrimEnd('\\', '/');
            fullTarget = Path.GetFullPath(targetPath).TrimEnd('\\', '/');
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return "folders.err.invalid";
        }

        if (string.Equals(fullCurrent, fullTarget, StringComparison.OrdinalIgnoreCase))
            return "folders.err.same";

        // Sürücü kökü (ör. D:\) doğrudan kullanıcı klasörü yapılmamalı.
        if (fullTarget.Length <= 3)
            return "folders.err.root";

        // Mevcut klasörün kendi içine taşıma döngü oluşturur.
        if (fullTarget.StartsWith(fullCurrent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return "folders.err.nested";

        var win = (windowsDir ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows)).TrimEnd('\\', '/');
        if (!string.IsNullOrEmpty(win) &&
            (string.Equals(fullTarget, win, StringComparison.OrdinalIgnoreCase) ||
             fullTarget.StartsWith(win + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
        {
            return "folders.err.system";
        }

        return null;
    }
}
