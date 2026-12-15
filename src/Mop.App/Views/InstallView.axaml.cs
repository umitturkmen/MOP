using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class InstallView : UserControl
{
    public InstallView() => InitializeComponent();

    private async void OnExportBundle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InstallViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"mop-apps-{DateTime.Now:yyyyMMdd}.json",
            DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType(Loc.T("install.bundle.type")) { Patterns = ["*.json"] }],
        });
        if (file is null)
            return;
        var json = await vm.ExportBundleJsonAsync();
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(json);
    }

    private async void OnImportBundle(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not InstallViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Loc.T("install.bundle.type")) { Patterns = ["*.json"] }],
        });
        if (files.Count == 0)
            return;
        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        vm.ImportBundleJson(await reader.ReadToEndAsync());
    }
}
