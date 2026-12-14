using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using Mop.App.ViewModels;

namespace Mop.App.Views;

public partial class RepairView : UserControl
{
    public RepairView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is RepairViewModel vm)
                vm.Output.CollectionChanged += ScrollToEnd;
        };
    }

    /// <summary>Yeni çıktı geldikçe en alta kaydır.</summary>
    private void ScrollToEnd(object? sender, NotifyCollectionChangedEventArgs e) =>
        Dispatcher.UIThread.Post(() => OutputScroll.ScrollToEnd(), DispatcherPriority.Background);
}
