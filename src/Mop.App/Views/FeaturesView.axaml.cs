using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;

namespace Mop.App.Views;

public partial class FeaturesView : UserControl
{
    public FeaturesView() => InitializeComponent();

    private async void OnMoveUserFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not FeaturesViewModel vm
            || sender is not Control { DataContext: UserFolderRow row }
            || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
        {
            return;
        }
        var picked = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (picked.Count == 0 || picked[0].TryGetLocalPath() is not { } path)
            return;
        await vm.MoveUserFolderAsync(row.Kind, path);
    }
}
