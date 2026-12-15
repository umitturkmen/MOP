using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mop.App.Controls;

/// <summary>
/// F3 tasarımının çok katmanlı yuvarlak depolama & sağlık halkası kontrolü.
/// Dış halka: Sistem/Programlar (mavi), Büyük Dosyalar (amber), Temizlenebilir/Vurgu (turuncu), Boş Alan (yeşil).
/// İç halka: Dolu alan / Temizlenebilir oranı.
/// </summary>
public sealed class StorageRingsControl : Control
{
    public static readonly StyledProperty<double> Segment1Property =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(Segment1), 0.35);

    public static readonly StyledProperty<double> Segment2Property =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(Segment2), 0.22);

    public static readonly StyledProperty<double> Segment3Property =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(Segment3), 0.14);

    public static readonly StyledProperty<double> Segment4Property =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(Segment4), 0.29);

    public static readonly StyledProperty<double> InnerPrimaryProperty =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(InnerPrimary), 0.62);

    public static readonly StyledProperty<double> InnerSecondaryProperty =
        AvaloniaProperty.Register<StorageRingsControl, double>(nameof(InnerSecondary), 0.26);

    public static readonly StyledProperty<string> CenterTitleProperty =
        AvaloniaProperty.Register<StorageRingsControl, string>(nameof(CenterTitle), "");

    public static readonly StyledProperty<string> CenterSubtitleProperty =
        AvaloniaProperty.Register<StorageRingsControl, string>(nameof(CenterSubtitle), "");

    static StorageRingsControl() => AffectsRender<StorageRingsControl>(
        Segment1Property, Segment2Property, Segment3Property, Segment4Property,
        InnerPrimaryProperty, InnerSecondaryProperty, CenterTitleProperty, CenterSubtitleProperty);

    public StorageRingsControl() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public double Segment1 { get => GetValue(Segment1Property); set => SetValue(Segment1Property, value); }
    public double Segment2 { get => GetValue(Segment2Property); set => SetValue(Segment2Property, value); }
    public double Segment3 { get => GetValue(Segment3Property); set => SetValue(Segment3Property, value); }
    public double Segment4 { get => GetValue(Segment4Property); set => SetValue(Segment4Property, value); }
    public double InnerPrimary { get => GetValue(InnerPrimaryProperty); set => SetValue(InnerPrimaryProperty, value); }
    public double InnerSecondary { get => GetValue(InnerSecondaryProperty); set => SetValue(InnerSecondaryProperty, value); }
    public string CenterTitle { get => GetValue(CenterTitleProperty); set => SetValue(CenterTitleProperty, value); }
    public string CenterSubtitle { get => GetValue(CenterSubtitleProperty); set => SetValue(CenterSubtitleProperty, value); }

    private static readonly Typeface TitleFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.ExtraBold);
    private static readonly Typeface SubFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.Medium);

    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size < 40)
            return;

        var cx = Bounds.Width / 2.0;
        var cy = Bounds.Height / 2.0;
        var center = new Point(cx, cy);

        var outerR = size * 0.42;
        var innerR = size * 0.315;
        var outerThick = Math.Clamp(size * 0.068, 8, 16);
        var innerThick = Math.Clamp(size * 0.046, 6, 11);

        var track = GetColor("MopSurfaceAlt", Color.Parse("#1F242E"));
        var accent = GetColor("MopAccent", Color.Parse("#FF5C28"));
        var ink = this.TryFindResource("MopInk", ActualThemeVariant, out var ir) && ir is IBrush ib ? ib : Brushes.White;
        var muted = this.TryFindResource("MopMuted", ActualThemeVariant, out var mr) && mr is IBrush mb ? mb : Brushes.Gray;

        // Arka iz halkaları
        context.DrawEllipse(null, new Pen(new SolidColorBrush(track), outerThick), center, outerR, outerR);
        context.DrawEllipse(null, new Pen(new SolidColorBrush(track), innerThick), center, innerR, innerR);

        // Dış halka segmentleri (boşluklu yuvarlak uçlu)
        var raw = new (double Val, Color Color)[]
        {
            (Math.Max(0, Segment1), Color.Parse("#3B82F6")), // Programlar / Sistem
            (Math.Max(0, Segment2), Color.Parse("#F59E0B")), // Büyük Dosyalar
            (Math.Max(0, Segment3), accent),                 // Temizlenebilir (Vurgu)
            (Math.Max(0, Segment4), Color.Parse("#22C55E")), // Boş Alan
        };
        var active = raw.Where(s => s.Val > 0.005).ToList();
        var sum = active.Sum(s => s.Val);
        if (sum > 0)
        {
            const double gapDeg = 9.0;
            var usableDeg = Math.Max(40, 360.0 - active.Count * gapDeg);
            var angle = -90.0;
            foreach (var (val, color) in active)
            {
                var sweep = Math.Max(4.0, (val / sum) * usableDeg);
                DrawArc(context, center, outerR, angle, sweep, new Pen(new SolidColorBrush(color), outerThick, lineCap: PenLineCap.Round));
                angle += sweep + gapDeg;
            }
        }

        // İç halka (Sağlık / Kullanım)
        var p1 = Math.Clamp(InnerPrimary, 0, 0.92);
        var p2 = Math.Clamp(InnerSecondary, 0, 0.92 - p1);
        var innerAngle = -90.0;
        if (p1 > 0.01)
        {
            var s1 = p1 * 340.0;
            DrawArc(context, center, innerR, innerAngle, s1, new Pen(new SolidColorBrush(Color.FromArgb(0xDD, accent.R, accent.G, accent.B)), innerThick, lineCap: PenLineCap.Round));
            innerAngle += s1 + 10.0;
        }
        if (p2 > 0.01)
        {
            var s2 = p2 * 340.0;
            DrawArc(context, center, innerR, innerAngle, s2, new Pen(new SolidColorBrush(Color.Parse("#22C55E")), innerThick, lineCap: PenLineCap.Round));
        }

        // Merkezdeki büyük değer ve alt metin
        var titleFt = new FormattedText(CenterTitle ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TitleFace, Math.Clamp(size * 0.13, 15, 28), ink);
        var subFt = new FormattedText(CenterSubtitle ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, SubFace, Math.Clamp(size * 0.062, 10.5, 13), muted);

        var totalH = titleFt.Height + (string.IsNullOrEmpty(CenterSubtitle) ? 0 : 2 + subFt.Height);
        var top = cy - totalH / 2.0;
        context.DrawText(titleFt, new Point(cx - titleFt.Width / 2.0, top));
        if (!string.IsNullOrEmpty(CenterSubtitle))
            context.DrawText(subFt, new Point(cx - subFt.Width / 2.0, top + titleFt.Height + 2));
    }

    private Color GetColor(string key, Color fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var res) && res is ISolidColorBrush sb ? sb.Color : fallback;

    private static void DrawArc(DrawingContext context, Point center, double radius, double startDeg, double sweepDeg, Pen pen)
    {
        if (sweepDeg <= 0.1)
            return;
        if (sweepDeg >= 359.5)
            sweepDeg = 359.5;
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
