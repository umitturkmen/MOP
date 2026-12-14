using Mop.Core.Localization;

namespace Mop.App.ViewModels;

/// <summary>Henüz yazılmamış bir modül: ne yapacağını ve hangi sürümde geleceğini gösterir.</summary>
public sealed class ModulePlaceholderViewModel(string key, string icon, string version) : PageViewModel(key, icon)
{
    public string Description { get; } = Loc.T($"{key}.desc");

    public string ComingIn { get; } = Loc.T("module.coming", version);

    public IReadOnlyList<string> Features { get; } = Loc.T($"{key}.features").Split('|');
}
