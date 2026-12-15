using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;
using Mop.Core.Localization;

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

    private async void OnSaveAutounattend(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not FeaturesViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "autounattend.xml",
            DefaultExtension = "xml",
            FileTypeChoices = [new FilePickerFileType(Loc.T("unattend.type")) { Patterns = ["*.xml"] }],
        });
        if (file is null)
            return;
        var xml = vm.BuildAutounattendXml();
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(xml);
    }
}
