using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mop.App.ViewModels;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class HardwareView : UserControl
{
    public HardwareView() => InitializeComponent();

    private async void OnSaveReport(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not HardwareViewModel vm || TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"MOP-{Environment.MachineName}-{DateTime.Now:yyyyMMdd}.txt",
            DefaultExtension = "txt",
            FileTypeChoices = [new FilePickerFileType(Loc.T("hardware.report.type")) { Patterns = ["*.txt"] }],
        });
        if (file is null)
            return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(vm.BuildReport());
    }
}
