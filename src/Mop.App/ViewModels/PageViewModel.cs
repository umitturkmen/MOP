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

    /// <summary>Ana sayfadaki modül listesinde görünen tek satırlık açıklama.</summary>
    public string Description { get; } = Loc.TryT($"{key}.desc") ?? "";

    /// <summary>Ana sayfadaki modül listesinde sağda görünen durum (ör. "v0.1.2 ile geliyor").</summary>
    public virtual string? StatusText => null;
}
