using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();

    private async void OnAddExclusion(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = true });
        foreach (var folder in folders)
        {
            if (folder.TryGetLocalPath() is { } path)
                vm.AddExclusion(path.TrimEnd('\\'));
        }
    }

    private async void OnCreateSupportBundle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"MOP-support-{DateTime.Now:yyyyMMdd-HHmm}.zip",
            DefaultExtension = "zip",
            FileTypeChoices = [new FilePickerFileType(Loc.T("settings.support.type")) { Patterns = ["*.zip"] }],
        });
        if (file is null)
            return;
        await using var stream = await file.OpenWriteAsync();
        await vm.CreateSupportBundleAsync(stream);
    }
}
