using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mop.Core.Localization;
using Mop.Core.Safety;

namespace Mop.App.Controls;

/// <summary>
/// Yeşil (güvenli), Sarı (tercih meselesi), Kırmızı (güvenilir değil) güvenlik damgası.
/// Üstüne gelince (ToolTip) ve tıklayınca (Flyout) o maddeye özgü spesifik açıklamayı gösterir.
/// </summary>
public partial class SafetyBadge : UserControl
{
    public static readonly StyledProperty<SafetyLevel> LevelProperty =
        AvaloniaProperty.Register<SafetyBadge, SafetyLevel>(nameof(Level), SafetyLevel.Safe);

    public static readonly StyledProperty<string?> ReasonProperty =
        AvaloniaProperty.Register<SafetyBadge, string?>(nameof(Reason));

    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<SafetyBadge, bool>(nameof(Compact));

    public SafetyBadge()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) => UpdateVisual();
        UpdateVisual();
    }

    public SafetyLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    public string? Reason
    {
        get => GetValue(ReasonProperty);
        set => SetValue(ReasonProperty, value);
    }

    public bool Compact
    {
        get => GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LevelProperty || change.Property == ReasonProperty || change.Property == CompactProperty)
            UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (PillButton is null)
            return;

        var (fgKey, bgKey, shortKey, fullKey) = Level switch
        {
            SafetyLevel.Safe => ("MopSafe", "MopSafeSoft", "safety.level.Safe", "safety.level.Safe.full"),
            SafetyLevel.Preference => ("MopWarn", "MopWarnSoft", "safety.level.Preference", "safety.level.Preference.full"),
            _ => ("MopDanger", "MopDangerSoft", "safety.level.Risky", "safety.level.Risky.full"),
        };

        var fg = FindBrush(fgKey, Level switch
        {
            SafetyLevel.Safe => Brushes.ForestGreen,
            SafetyLevel.Preference => Brushes.DarkGoldenrod,
            _ => Brushes.IndianRed,
        });
        var bg = FindBrush(bgKey, Brushes.Transparent);

        PillButton.Background = bg;
        PillButton.BorderBrush = fg;
        Dot.Fill = fg;
        LabelText.Foreground = fg;
        LabelText.Text = Loc.T(shortKey);
        LabelText.IsVisible = !Compact;
        PillButton.Padding = Compact ? new Thickness(5) : new Thickness(7, 2);

        var fullTitle = Loc.T(fullKey);
        var reason = string.IsNullOrWhiteSpace(Reason) ? fullTitle : Reason;

        FlyoutDot.Fill = fg;
        FlyoutTitle.Foreground = fg;
        FlyoutTitle.Text = fullTitle;
        FlyoutReason.Text = reason;

        ToolTip.SetTip(PillButton, $"{fullTitle}\n{reason}");
    }

    private IBrush FindBrush(string key, IBrush fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : fallback;
}
