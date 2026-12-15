using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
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
        Treemap.ContextMenuRequested += (_, hit) =>
        {
            var matchingEntry = Vm?.Entries.FirstOrDefault(e => e.Path.Equals(hit.Path, StringComparison.OrdinalIgnoreCase));
            ShowItemContextMenu(Treemap, hit.Path, hit.Size, hit.Directory, matchingEntry);
        };
        BubbleMap.DirectoryOpened += (_, node) => Vm?.Open(node);
        BubbleMap.EntryToggled += (_, entry) => Vm?.ToggleEntry(entry);
        BubbleMap.Hovered += (_, hit) =>
        {
            if (Vm is { } vm)
                vm.HoverText = hit is { } h ? $"{h.Path}  ({ByteSize.Format(h.Size)})" : null;
        };
        BubbleMap.ContextMenuRequested += (_, entry) =>
            ShowItemContextMenu(BubbleMap, entry.Path, entry.Size, entry.Directory, entry);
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

    private void OnFolderEntryRightTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: FolderEntry entry } control)
        {
            e.Handled = true;
            ShowItemContextMenu(control, entry.Path, entry.Size, entry.Directory, entry);
        }
    }

    private void OnSelectablePathRightTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control { DataContext: SelectablePath item } control)
        {
            e.Handled = true;
            ShowItemContextMenu(control, item.Path, 0, null, null);
        }
    }

    private void ShowItemContextMenu(Control target, string path, long size, Mop.Core.DiskAnalysis.DiskNode? directory, FolderEntry? entry)
    {
        if (Vm is not { } vm)
            return;

        var menu = new ContextMenu();
        var items = new List<object>();

        if (directory is not null)
        {
            var openItem = new MenuItem { Header = Loc.T("disk.ctx.open") };
            openItem.Click += (_, _) => vm.Open(directory);
            items.Add(openItem);
        }

        var revealItem = new MenuItem { Header = Loc.T("disk.ctx.reveal") };
        revealItem.Click += (_, _) => vm.RevealPathCommand.Execute(path);
        items.Add(revealItem);

        var copyItem = new MenuItem { Header = Loc.T("disk.ctx.copypath") };
        copyItem.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(path);
                vm.HoverText = Loc.T("disk.ctx.copied");
            }
        };
        items.Add(copyItem);

        var lockersItem = new MenuItem { Header = Loc.T("disk.ctx.lockers") };
        lockersItem.Click += async (_, _) => await vm.FindLockersAsync(path);
        items.Add(lockersItem);

        if (entry is { IsDirectory: true })
        {
            var moveItem = new MenuItem { Header = Loc.T("disk.ctx.move") };
            moveItem.Click += async (_, _) =>
            {
                if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
                    return;
                var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { AllowMultiple = false, Title = Loc.T("disk.move.pick") });
                if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } dest)
                    await vm.MoveFolderAsync(entry, dest);
            };
            items.Add(moveItem);
        }

        items.Add(new Separator());

        var recycleItem = new MenuItem { Header = Loc.T("disk.ctx.recycle") };
        recycleItem.Click += (_, _) =>
        {
            if (entry is not null)
                vm.RecycleCommand.Execute(entry);
            else
                vm.RecyclePathCommand.Execute((path, size));
        };
        items.Add(recycleItem);

        menu.ItemsSource = items;
        menu.Open(target);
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
