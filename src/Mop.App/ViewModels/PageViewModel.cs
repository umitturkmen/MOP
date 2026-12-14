using CommunityToolkit.Mvvm.ComponentModel;
using Mop.Core.Localization;

namespace Mop.App.ViewModels;

/// <summary>Yan menüdeki her sayfanın ortak bilgileri.</summary>
public abstract class PageViewModel(string key, string icon) : ObservableObject
{
    /// <summary>Sayfanın sabit kimliği (ör. "settings").</summary>
    public string Key { get; } = key;

    /// <summary>Segoe Fluent Icons karakteri.</summary>
    public string Icon { get; } = icon;

    public string Title { get; } = Loc.T($"nav.{key}");
}
