using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Mop.App.Controls;
using Mop.App.ViewModels;
using Mop.Core.Formatting;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class DiskView : UserControl
{
    public DiskView()
    {
        InitializeComponent();
        Treemap.DirectoryOpened += (_, node) => Vm?.Open(node);
        Treemap.Hovered += (_, hit) =>
        {
            if (Vm is { } vm)
                vm.HoverText = hit is { } h ? $"{h.Path}  ({ByteSize.Format(h.Size)})" : null;
        };
        BubbleMap.DirectoryOpened += (_, node) => Vm?.Open(node);
        BubbleMap.EntryToggled += (_, entry) => Vm?.ToggleEntry(entry);
        BubbleMap.Hovered += (_, hit) =>
        {
            if (Vm is { } vm)
                vm.HoverText = hit is { } h ? $"{h.Path}  ({ByteSize.Format(h.Size)})" : null;
        };
        foreach (var (key, color) in FileTypes.Colors)
            Legend.Children.Add(LegendRow(Loc.T($"disk.type.{key}"), color));
    }

    private DiskViewModel? Vm => DataContext as DiskViewModel;

    private static StackPanel LegendRow(string text, Color color) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 10,
        Children =
        {
            new Rectangle { Width = 14, Height = 14, RadiusX = 3, RadiusY = 3, Fill = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    private async void OnChooseFolder(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm)
            return;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
            await vm.ScanCommand.ExecuteAsync(path);
    }

    private async void OnFindLockers(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            await vm.FindLockersAsync(path);
    }

    private async void OnMoveFolder(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm || (sender as Control)?.DataContext is not FolderEntry entry)
            return;
        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, Title = Mop.Core.Localization.Loc.T("disk.move.pick") });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } target)
            await vm.MoveFolderAsync(entry, target);
    }

    private async void OnSaveSnapshot(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"MOP-scan-{DateTime.Now:yyyyMMdd-HHmm}.mopscan",
            DefaultExtension = "mopscan",
            FileTypeChoices = [new FilePickerFileType("MOP scan") { Patterns = ["*.mopscan"] }],
        });
        if (file is null)
            return;
        await using var stream = await file.OpenWriteAsync();
        await vm.SaveSnapshotAsync(stream);
    }

    private async void OnLoadSnapshot(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm)
            return;
        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("MOP scan") { Patterns = ["*.mopscan"] }],
        });
        if (files.Count == 0)
            return;
        await using var stream = await files[0].OpenReadAsync();
        await vm.LoadSnapshotAsync(stream);
    }

    private async void OnExportCsv(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage || Vm is not { } vm)
            return;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"MOP-largest-{DateTime.Now:yyyyMMdd}.csv",
            DefaultExtension = "csv",
            FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"] }],
        });
        if (file is null)
            return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(true));
        await writer.WriteAsync(vm.LargestFilesCsv());
    }

    private void OnEntryDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (Vm is { SelectedEntry: { } entry } vm)
            vm.OpenEntryCommand.Execute(entry);
    }

    private async void OnRecoverDeletedFile(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage
            || Vm is not { } vm
            || sender is not Control { DataContext: DeletedFileRow row })
        {
            return;
        }
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = row.Name,
        });
        if (file?.TryGetLocalPath() is { } path)
            await vm.RecoverDeletedFileAsync(row, path);
    }
}
