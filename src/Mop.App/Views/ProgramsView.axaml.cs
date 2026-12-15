using Avalonia.Controls;
using Avalonia.Input;
using Mop.App.ViewModels;
using Mop.Core.Formatting;
using Mop.Core.Localization;

namespace Mop.App.Views;

public partial class ProgramsView : UserControl
{
    public ProgramsView()
    {
        InitializeComponent();
        SizeBar.Hovered += (_, app) =>
        {
            if (Vm is { } vm)
            {
                vm.HoverSummary = app is null
                    ? null
                    : $"{app.Name}   —   {(app.SizeBytes is { } s ? ByteSize.Format(s) : "")}";
            }
        };
        SizeBar.AppClicked += (_, app) => Vm?.SelectByApp(app);
    }

    private ProgramsViewModel? Vm => DataContext as ProgramsViewModel;

    private void OnAppRowRightTapped(object? sender, TappedEventArgs e)
    {
        if (Vm is not { } vm || sender is not Control { DataContext: ProgramListRow { Item: { } item } } control)
            return;

        e.Handled = true;
        var menu = new ContextMenu();
        var items = new List<object>();

        var uninstall = new MenuItem { Header = Loc.T("programs.bcu.uninstall") };
        uninstall.Click += (_, _) =>
        {
            item.IsChecked = true;
            vm.UninstallCommand.Execute(null);
        };
        items.Add(uninstall);

        var uninstallQuiet = new MenuItem { Header = Loc.T("programs.bcu.uninstall_quiet") };
        uninstallQuiet.Click += (_, _) =>
        {
            item.IsChecked = true;
            vm.UninstallQuietCommand.Execute(null);
        };
        items.Add(uninstallQuiet);

        var scanLeftovers = new MenuItem { Header = Loc.T("programs.bcu.scan_leftovers") };
        scanLeftovers.Click += (_, _) => vm.ScanLeftoversCommand.Execute(item);
        items.Add(scanLeftovers);

        items.Add(new Separator());

        if (item.CanOpenFolder)
        {
            var openFolder = new MenuItem { Header = Loc.T("programs.bcu.open_folder") };
            openFolder.Click += (_, _) => vm.OpenInstallFolderCommand.Execute(item);
            items.Add(openFolder);
        }

        if (item.CanReset)
        {
            var reset = new MenuItem { Header = Loc.T("programs.reset") };
            reset.Click += (_, _) => vm.ResetAppCommand.Execute(item);
            items.Add(reset);
        }

        var props = new MenuItem { Header = Loc.T("programs.bcu.properties") };
        props.Click += (_, _) =>
        {
            vm.SelectByApp(item.App);
            vm.ShowProperties = true;
        };
        items.Add(props);

        menu.ItemsSource = items;
        menu.Open(control);
    }
}
