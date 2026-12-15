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

    private async void OnExportProfile(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"mop-profile-{DateTime.Now:yyyyMMdd}.json",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType(Loc.T("settings.profiles.type")) { Patterns = ["*.json"] }],
        });
        if (file is null)
            return;
        var json = await vm.ExportProfileJsonAsync();
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(json);
    }

    private async void OnImportProfile(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Loc.T("settings.profiles.type")) { Patterns = ["*.json"] }],
        });
        if (files.Count == 0)
            return;
        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();
        await vm.ImportProfileJsonAsync(json);
    }
}
