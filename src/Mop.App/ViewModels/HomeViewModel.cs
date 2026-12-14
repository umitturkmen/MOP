using CommunityToolkit.Mvvm.Input;
using Mop.Core.Abstractions;
using Mop.Core.Localization;

namespace Mop.App.ViewModels;

public sealed partial class HomeViewModel(ISystemInfo systemInfo, Action<PageViewModel> navigate) : PageViewModel("home", "\uE80F")
{
    private readonly SystemSummary _summary = systemInfo.GetSummary();

    public string OsName => _summary.OsName;
    public string OsVersion => _summary.OsVersion;
    public string Architecture => _summary.Architecture;
    public string MachineName => _summary.MachineName;
    public string AdminStatus => Loc.T(_summary.IsElevated ? "home.admin.yes" : "home.admin.no");

    /// <summary>Ana sayfada listelenen modüller (ana pencere doldurur).</summary>
    public IReadOnlyList<ModulePlaceholderViewModel> Modules { get; set; } = [];

    [RelayCommand]
    private void Open(PageViewModel page) => navigate(page);
}
