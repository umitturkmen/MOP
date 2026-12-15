using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;

namespace Mop.App.Views;

public partial class StartupView : UserControl
{
    public StartupView() => InitializeComponent();

    private async void OnBrowseShortcut(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || DataContext is not StartupViewModel vm)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Programs") { Patterns = ["*.exe", "*.bat", "*.cmd"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            vm.NewShortcutTarget = path;
            vm.NewShortcutName ??= System.IO.Path.GetFileNameWithoutExtension(path);
        }
    }
}
