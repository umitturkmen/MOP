using Avalonia.Controls;
using Mop.App.ViewModels;

namespace Mop.App.Views;

public partial class ScanResultsView : UserControl
{
    public ScanResultsView()
    {
        InitializeComponent();
        ResultRings.SegmentClicked += (_, seg) => (DataContext as ScanResultsViewModel)?.HandleRingClick(seg);
    }
}
