using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Mop.App.Controls;

/// <summary>Çok katmanlı halkadaki etkileşimli tek bir segment.</summary>
public sealed record RingSegment(
    string Key,
    string Label,
    string ValueText,
    double Weight,
    Color Color,
    int RingIndex); // 0: dış (depolama kırılımı), 1: orta (sürücüler), 2: iç (sağlık/doluluk)

/// <summary>
/// 3 katmanlı, çok renkli, segmentleri arasında net boşluk bırakan ve üzerine gelince / tıklayınca
/// seçim yapılabilen etkileşimli depolama & sağlık halkası kontrolü.
/// </summary>
public sealed class StorageRingsControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<RingSegment>?> SegmentsProperty =
        AvaloniaProperty.Register<StorageRingsControl, IReadOnlyList<RingSegment>?>(nameof(Segments));

    public static readonly StyledProperty<string> CenterTitleProperty =
        AvaloniaProperty.Register<StorageRingsControl, string>(nameof(CenterTitle), "");

    public static readonly StyledProperty<string> CenterSubtitleProperty =
        AvaloniaProperty.Register<StorageRingsControl, string>(nameof(CenterSubtitle), "");

    public event EventHandler<RingSegment>? SegmentClicked;
    public event EventHandler<RingSegment?>? SegmentHovered;

    private readonly List<ArcHit> _hits = [];
    private string? _hoveredKey;
    private string? _selectedKey;

    private sealed record ArcHit(RingSegment Segment, double InnerR, double OuterR, double StartDeg, double SweepDeg);

    static StorageRingsControl() => AffectsRender<StorageRingsControl>(SegmentsProperty, CenterTitleProperty, CenterSubtitleProperty);

    public StorageRingsControl() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public IReadOnlyList<RingSegment>? Segments
    {
        get => GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public string CenterTitle
    {
        get => GetValue(CenterTitleProperty);
        set => SetValue(CenterTitleProperty, value);
    }

    public string CenterSubtitle
    {
        get => GetValue(CenterSubtitleProperty);
        set => SetValue(CenterSubtitleProperty, value);
    }

    private static readonly Typeface TitleFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.ExtraBold);
    private static readonly Typeface SubFace = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.Medium);

    public override void Render(DrawingContext context)
    {
        _hits.Clear();
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size < 50)
            return;

        var cx = Bounds.Width / 2.0;
        var cy = Bounds.Height / 2.0;
        var center = new Point(cx, cy);

        // 3 halka arasında net radyal boşluk (hiçbir halka diğerine temas etmez!)
        var specs = new (double Radius, double Thick)[]
        {
            (size * 0.44, Math.Clamp(size * 0.048, 7.5, 11.0)),  // Dış halka: Depolama kırılımı
            (size * 0.355, Math.Clamp(size * 0.040, 6.5, 9.0)),  // Orta halka: Sürücüler (C:, D:, F:, G:, U:)
            (size * 0.28, Math.Clamp(size * 0.032, 5.5, 7.5)),   // İç halka: Sağlık & Bakım dengesi
        };

        var track = GetColor("MopSurfaceAlt", Color.Parse("#1F242E"));
        var ink = this.TryFindResource("MopInk", ActualThemeVariant, out var ir) && ir is IBrush ib ? ib : Brushes.White;
        var muted = this.TryFindResource("MopMuted", ActualThemeVariant, out var mr) && mr is IBrush mb ? mb : Brushes.Gray;

        var all = Segments ?? [];
        var hasHover = _hoveredKey is not null;

        for (var ringIdx = 0; ringIdx < specs.Length; ringIdx++)
        {
            var (radius, thick) = specs[ringIdx];
            // İnce arka iz
            context.DrawEllipse(null, new Pen(new SolidColorBrush(track), thick * 0.7), center, radius, radius);

            var ringSegs = all.Where(s => s.RingIndex == ringIdx && s.Weight > 0).ToList();
            if (ringSegs.Count == 0)
                continue;

            var sum = ringSegs.Sum(s => s.Weight);
            if (sum <= 0)
                continue;

            // Round uç taşmasını (thick) hesaba katarak segmentler arasında net görünür boşluk bırak!
            var capAngleDeg = (thick / radius) * (180.0 / Math.PI);
            var visualGapDeg = Math.Max(4.5, capAngleDeg + 3.2);
            var totalGap = ringSegs.Count > 1 ? ringSegs.Count * visualGapDeg : 0;
            var usableDeg = Math.Max(30.0, 360.0 - totalGap);

            // Çok küçük segmentler bile seçilebilsin diye en az 6 derece ayır.
            const double minSweep = 6.0;
            var rawSweeps = ringSegs.Select(s => Math.Max(minSweep, (s.Weight / sum) * usableDeg)).ToList();
            var rawTotal = rawSweeps.Sum();
            var scale = rawTotal > usableDeg ? usableDeg / rawTotal : 1.0;

            var angle = -90.0;
            for (var i = 0; i < ringSegs.Count; i++)
            {
                var seg = ringSegs[i];
                var sweep = rawSweeps[i] * scale;
                var isHovered = string.Equals(_hoveredKey, seg.Key, StringComparison.Ordinal);
                var isSelected = string.Equals(_selectedKey, seg.Key, StringComparison.Ordinal);

                var drawThick = isHovered ? thick + 2.8 : isSelected ? thick + 1.6 : thick;
                byte alpha = isHovered || isSelected ? (byte)255 : hasHover ? (byte)115 : (byte)235;
                var brush = new SolidColorBrush(Color.FromArgb(alpha, seg.Color.R, seg.Color.G, seg.Color.B));

                DrawArc(context, center, radius, angle, sweep, new Pen(brush, drawThick, lineCap: PenLineCap.Round));

                // Hit-test bandı: biraz cömert tutalım ki hover/tıklama çok rahat olsun
                _hits.Add(new ArcHit(seg, radius - thick * 0.72, radius + thick * 0.72, NormalizeDeg(angle), sweep));
                angle += sweep + visualGapDeg;
            }
        }

        // Merkezdeki canlı başlık & alt metin: hover/seçim varsa o segmentin bilgisi!
        var activeSeg = all.FirstOrDefault(s => string.Equals(s.Key, _hoveredKey, StringComparison.Ordinal))
            ?? all.FirstOrDefault(s => string.Equals(s.Key, _selectedKey, StringComparison.Ordinal));

        var title = activeSeg?.ValueText ?? CenterTitle ?? "";
        var sub = activeSeg?.Label ?? CenterSubtitle ?? "";
        var titleBrush = activeSeg is not null ? new SolidColorBrush(activeSeg.Color) : ink;

        var titleFt = new FormattedText(title, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TitleFace, Math.Clamp(size * 0.115, 14, 24), titleBrush)
        {
            MaxTextWidth = size * 0.44,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        var subFt = new FormattedText(sub, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, SubFace, Math.Clamp(size * 0.056, 10, 12.5), muted)
        {
            MaxTextWidth = size * 0.44,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        var totalH = titleFt.Height + (string.IsNullOrEmpty(sub) ? 0 : 2 + subFt.Height);
        var top = cy - totalH / 2.0;
        context.DrawText(titleFt, new Point(cx - titleFt.Width / 2.0, top));
        if (!string.IsNullOrEmpty(sub))
            context.DrawText(subFt, new Point(cx - subFt.Width / 2.0, top + titleFt.Height + 2));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitTest(e.GetPosition(this));
        var key = hit?.Key;
        if (!string.Equals(_hoveredKey, key, StringComparison.Ordinal))
        {
            _hoveredKey = key;
            InvalidateVisual();
            SegmentHovered?.Invoke(this, hit);
        }
        Cursor = hit is not null ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoveredKey is not null)
        {
            _hoveredKey = null;
            InvalidateVisual();
            SegmentHovered?.Invoke(this, null);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        var hit = HitTest(e.GetPosition(this));
        if (hit is null)
        {
            if (_selectedKey is not null)
            {
                _selectedKey = null;
                InvalidateVisual();
            }
            return;
        }
        _selectedKey = hit.Key;
        InvalidateVisual();
        SegmentClicked?.Invoke(this, hit);
    }

    private RingSegment? HitTest(Point pt)
    {
        var dx = pt.X - Bounds.Width / 2.0;
        var dy = pt.Y - Bounds.Height / 2.0;
        var r = Math.Sqrt(dx * dx + dy * dy);
        var deg = NormalizeDeg(Math.Atan2(dy, dx) * 180.0 / Math.PI);

        foreach (var hit in _hits)
        {
            if (r < hit.InnerR || r > hit.OuterR)
                continue;
            var rel = NormalizeDeg(deg - hit.StartDeg);
            if (rel <= hit.SweepDeg + 1.5)
                return hit.Segment;
        }
        return null;
    }

    private static double NormalizeDeg(double deg)
    {
        var m = deg % 360.0;
        return m < 0 ? m + 360.0 : m;
    }

    private Color GetColor(string key, Color fallback) =>
        this.TryFindResource(key, ActualThemeVariant, out var res) && res is ISolidColorBrush sb ? sb.Color : fallback;

    private static void DrawArc(DrawingContext context, Point center, double radius, double startDeg, double sweepDeg, Pen pen)
    {
        if (sweepDeg <= 0.2)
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
