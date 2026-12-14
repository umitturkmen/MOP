using Avalonia.Markup.Xaml;
using Mop.Core.Localization;

namespace Mop.App.MarkupExtensions;

/// <summary>XAML'da çeviri: Text="{l:T nav.home}". Metin pencere kurulurken okunur.</summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
