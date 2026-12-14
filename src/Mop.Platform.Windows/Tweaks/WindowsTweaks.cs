using Mop.Core;
using Mop.Core.Abstractions;
using Mop.Core.Localization;
using Mop.Core.Tweaks;

namespace Mop.Platform.Windows.Tweaks;

public static class WindowsTweaks
{
    public static string BackupFolder => Path.Combine(AppPaths.DataDir, "tweak-backups");

    public static TweakService CreateService(IElevation? elevation)
    {
        var (_, tweaks) = WindowsTweakCatalog.Load(Loc.Language, Environment.OSVersion.Version.Build);
        return new TweakService(tweaks, new TweakEngine(new WindowsTweakRegistry(), BackupFolder), elevation);
    }
}
