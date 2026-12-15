using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Mop.App.Controls;

/// <summary>
/// Ana sayfadaki kapsamlı sistem taraması sırasında 60fps zaman-bazlı, kesintisiz sonsuz dönen
/// çok katmanlı dairesel radar ve süzülen ilerleme animasyonu.
/// </summary>
public sealed class ScanRadarControl : Control
{
    public static readonly StyledProperty<bool> IsActiveProperty =
        AvaloniaProperty.Register<ScanRadarControl, bool>(nameof(IsActive));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ScanRadarControl, double>(nameof(Progress));

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private double _displayProgress;
    private double _lastSeconds;

    static ScanRadarControl() => AffectsRender<ScanRadarControl>(IsActiveProperty, ProgressProperty);

    public ScanRadarControl()
    {
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) =>
        {
            var now = _clock.Elapsed.TotalSeconds;
            var dt = Math.Clamp(now - _lastSeconds, 0.001, 0.1);
            _lastSeconds = now;

            var target = Math.Clamp(Progress, 0, 1);
            // Gerçek hedefe yumuşak süzülme (exponential ease); hedefin altına düşmez.
            if (target < _displayProgress && target <= 0.01)
                _displayProgress = target;
            else
                _displayProgress += (target - _displayProgress) * Math.Min(1.0, dt * 6.5);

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
            {
                _displayProgress = Math.Clamp(Progress, 0, 1);
                _clock.Restart();
                _lastSeconds = 0;
                _timer.Start();
            }
            else
            {
                _timer.Stop();
                _clock.Stop();
            }
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
        _clock.Stop();
    }

    private static readonly Typeface BoldFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.ExtraBold);

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size < 20)
            return;

        var t = _clock.Elapsed.TotalSeconds;
        var cx = Bounds.Width / 2.0;
        var cy = Bounds.Height / 2.0;
        var center = new Point(cx, cy);
        var outerR = size * 0.44;
        var midR = size * 0.35;
        var innerR = size * 0.255;

        var accent = this.TryFindResource("MopAccent", ActualThemeVariant, out var accRes) && accRes is ISolidColorBrush ab
            ? ab.Color
            : Color.Parse("#FF5C28");
        var track = this.TryFindResource("MopSurfaceAlt", ActualThemeVariant, out var trkRes) && trkRes is ISolidColorBrush tb
            ? tb.Color
            : Color.Parse("#1F242E");

        // 1. Nabız atan yumuşak dış parıltı (kesintisiz sinüs)
        var pulse = 1.0 + Math.Sin(t * 2.4) * 0.045;
        var glowBrush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.52, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.52, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(0x36, accent.R, accent.G, accent.B), 0),
                new GradientStop(Color.FromArgb(0x14, accent.R, accent.G, accent.B), 0.55),
                new GradientStop(Color.FromArgb(0x00, accent.R, accent.G, accent.B), 1),
            ],
        };
        context.DrawEllipse(glowBrush, null, center, outerR * 1.16 * pulse, outerR * 1.16 * pulse);

        // 2. Radar tarama konisi (kuyruk izi bırakarak kesintisiz döner)
        var sweepAngle = t * 135.0; // sınırsız sürekli açı — asla zıplamaz
        const int trailSteps = 10;
        for (var i = 0; i < trailSteps; i++)
        {
            var frac = (double)(i + 1) / trailSteps;
            var alpha = (byte)(frac * frac * 42);
            var startDeg = sweepAngle - (trailSteps - i) * 7.5;
            DrawSector(context, center, outerR * 0.96, startDeg, 8.0, new SolidColorBrush(Color.FromArgb(alpha, accent.R, accent.G, accent.B)));
        }

        // 3. Sabit kılavuz halkaları
        context.DrawEllipse(null, new Pen(new SolidColorBrush(track), 5), center, outerR, outerR);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x28, accent.R, accent.G, accent.B)), 1.2), center, midR, midR);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x1C, accent.R, accent.G, accent.B)), 1), center, innerR, innerR);

        // 4. Dış ilerleme yayı (yumuşak süzülen gerçek yüzde)
        var pct = Math.Clamp(_displayProgress, 0, 1);
        if (pct > 0.005)
        {
            var progSweep = pct * 359.5;
            DrawArc(context, center, outerR, -90, progSweep, new Pen(new SolidColorBrush(accent), 5, lineCap: PenLineCap.Round));

            // İlerleme ucunda parlayan nokta
            var tipRad = (-90 + progSweep) * Math.PI / 180.0;
            var tipPt = new Point(cx + Math.Cos(tipRad) * outerR, cy + Math.Sin(tipRad) * outerR);
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x66, accent.R, accent.G, accent.B)), null, tipPt, 6.5, 6.5);
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb(0xFF, (byte)Math.Min(255, accent.R + 60), (byte)Math.Min(255, accent.G + 80), (byte)Math.Min(255, accent.B + 80))), null, tipPt, 3.2, 3.2);
        }

        // 5. Orta halka: kesintisiz ileri dönen çift yay + uydu
        var midAngle = t * 135.0;
        DrawArc(context, center, midR, midAngle - 95, 95, new Pen(new SolidColorBrush(accent), 2.6, lineCap: PenLineCap.Round));
        DrawArc(context, center, midR, midAngle + 85, 45, new Pen(new SolidColorBrush(Color.FromArgb(0x66, accent.R, accent.G, accent.B)), 2.0, lineCap: PenLineCap.Round));
        var headRad = midAngle * Math.PI / 180.0;
        var headPt = new Point(cx + Math.Cos(headRad) * midR, cy + Math.Sin(headRad) * midR);
        context.DrawEllipse(new SolidColorBrush(accent), null, headPt, 3.5, 3.5);

        // 6. İç halka: ters yönde kesintisiz dönen çift ince yay (sürekli t kullandığı için asla teklemez!)
        var innerAngle = -t * 92.0;
        DrawArc(context, center, innerR, innerAngle, 110, new Pen(new SolidColorBrush(Color.FromArgb(0xAA, accent.R, accent.G, accent.B)), 2.0, lineCap: PenLineCap.Round));
        DrawArc(context, center, innerR, innerAngle + 180, 65, new Pen(new SolidColorBrush(Color.FromArgb(0x48, accent.R, accent.G, accent.B)), 1.5, lineCap: PenLineCap.Round));

        // 7. Merkezdeki yüzde metni
        var pctText = $"{(int)Math.Round(pct * 100)}%";
        var fg = this.TryFindResource("MopInk", ActualThemeVariant, out var ink) && ink is IBrush b ? b : Brushes.White;
        var ft = new FormattedText(pctText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, BoldFace, Math.Clamp(size * 0.175, 18, 32), fg);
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

    private static void DrawSector(DrawingContext context, Point center, double radius, double startDeg, double sweepDeg, IBrush fill)
    {
        var startRad = startDeg * Math.PI / 180.0;
        var endRad = (startDeg + sweepDeg) * Math.PI / 180.0;
        var startPt = new Point(center.X + Math.Cos(startRad) * radius, center.Y + Math.Sin(startRad) * radius);
        var endPt = new Point(center.X + Math.Cos(endRad) * radius, center.Y + Math.Sin(endRad) * radius);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(center, isFilled: true);
            ctx.LineTo(startPt);
            ctx.ArcTo(endPt, new Size(radius, radius), 0, sweepDeg > 180, SweepDirection.Clockwise);
            ctx.LineTo(center);
            ctx.EndFigure(isClosed: true);
        }
        context.DrawGeometry(fill, null, geo);
    }
}
