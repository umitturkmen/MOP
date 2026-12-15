using Avalonia.Controls;
using Mop.App.ViewModels;

namespace Mop.App.Views;

public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        HomeRings.SegmentClicked += (_, seg) => (DataContext as HomeViewModel)?.HandleRingClick(seg);
    }
}
