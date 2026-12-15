using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Mop.App.Controls;

/// <summary>
/// Ana sayfadaki kapsamlı sistem taraması sırasında dönen çok katmanlı dairesel yükleme / radar animasyonu.
/// </summary>
public sealed class ScanRadarControl : Control
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<ScanRadarControl, bool>(nameof(IsActive));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ScanRadarControl, double>(nameof(Progress));

    private readonly DispatcherTimer _timer;
    private double _angle;
    private double _pulse;

    static ScanRadarControl() => AffectsRender<ScanRadarControl>(IsActiveProperty, ProgressProperty);

    public ScanRadarControl()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _timer.Tick += (_, _) =>
        {
            _angle = (_angle + 4.5) % 360;
            _pulse = (_pulse + 0.08) % (Math.PI * 2);
            InvalidateVisual();
        };
    }

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty)
        {
            if (IsActive)
                _timer.Start();
            else
                _timer.Stop();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    private static readonly Typeface BoldFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.Bold);

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size < 20)
            return;

        var cx = Bounds.Width / 2.0;
        var cy = Bounds.Height / 2.0;
        var center = new Point(cx, cy);
        var outerR = size * 0.44;
        var midR = size * 0.34;
        var innerR = size * 0.24;

        var accent = Color.Parse("#3DBDB2");
        var accentSoft = Color.Parse("#333DBDB2");
        var track = Color.Parse("#2B373D");

        // Nabız atan yumuşak arka plan halkası
        var pulseScale = 1.0 + Math.Sin(_pulse) * 0.05;
        var glowBrush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#443DBDB2"), 0),
                new GradientStop(Color.Parse("#003DBDB2"), 1),
            ],
        };
        context.DrawEllipse(glowBrush, null, center, outerR * 1.12 * pulseScale, outerR * 1.12 * pulseScale);

        // Sabit iz halkaları
        context.DrawEllipse(null, new Pen(new SolidColorBrush(track), 4), center, outerR, outerR);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(accentSoft), 1.5), center, midR, midR);

        // İlerleme yayı (dış halka)
        var pct = Math.Clamp(Progress, 0, 1);
        if (pct > 0.01)
            DrawArc(context, center, outerR, -90, pct * 359.5, new Pen(new SolidColorBrush(accent), 4.5, lineCap: PenLineCap.Round));

        // Dönen radar yayı (orta halka)
        DrawArc(context, center, midR, _angle, 110, new Pen(new SolidColorBrush(Color.Parse("#6EE0D6")), 3, lineCap: PenLineCap.Round));
        // Ters yönde dönen ince iç yay
        DrawArc(context, center, innerR, 360 - (_angle * 1.4 % 360), 80, new Pen(new SolidColorBrush(Color.Parse("#883DBDB2")), 2, lineCap: PenLineCap.Round));

        // Dönen küçük uydu noktası
        var rad = _angle * Math.PI / 180.0;
        var dotPt = new Point(cx + Math.Cos(rad) * midR, cy + Math.Sin(rad) * midR);
        context.DrawEllipse(new SolidColorBrush(Color.Parse("#9BF5EC")), null, dotPt, 4, 4);

        // Ortadaki yüzde metni
        var pctText = $"{(int)Math.Round(pct * 100)}%";
        var fg = this.TryFindResource("MopInk", ActualThemeVariant, out var ink) && ink is IBrush b ? b : Brushes.White;
        var ft = new FormattedText(pctText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, BoldFace, Math.Clamp(size * 0.16, 16, 28), fg);
        context.DrawText(ft, new Point(cx - ft.Width / 2.0, cy - ft.Height / 2.0));
    }

    private static void DrawArc(DrawingContext context, Point center, double radius, double startDeg, double sweepDeg, Pen pen)
    {
        var startRad = startDeg * Math.PI / 180.0;
        var endRad = (startDeg + sweepDeg) * Math.PI / 180.0;
        var startPt = new Point(center.X + Math.Cos(startRad) * radius, center.Y + Math.Sin(startRad) * radius);
        var endPt = new Point(center.X + Math.Cos(endRad) * radius, center.Y + Math.Sin(endRad) * radius);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(startPt, isFilled: false);
            ctx.ArcTo(endPt, new Size(radius, radius), 0, sweepDeg > 180, SweepDirection.Clockwise);
            ctx.EndFigure(isClosed: false);
        }
        context.DrawGeometry(null, pen, geo);
    }
}
