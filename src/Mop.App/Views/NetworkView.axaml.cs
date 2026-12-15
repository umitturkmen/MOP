using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class NetworkView : UserControl
{
    public NetworkView() => InitializeComponent();

    private async void OnBlockApp(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not NetworkViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Loc.T("network.fw.type")) { Patterns = ["*.exe"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            await vm.BlockAppAsync(path);
    }
}
