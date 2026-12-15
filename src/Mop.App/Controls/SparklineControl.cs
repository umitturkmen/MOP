using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mop.App.Controls;

/// <summary>
/// Üst telemetri şeridindeki canlı CPU / RAM çizgi grafiği (sparkline).
/// </summary>
public sealed class SparklineControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<SparklineControl, IReadOnlyList<double>?>(nameof(Values));

    public static readonly StyledProperty<IBrush?> StrokeProperty =
        AvaloniaProperty.Register<SparklineControl, IBrush?>(nameof(Stroke));

    static SparklineControl() => AffectsRender<SparklineControl>(ValuesProperty, StrokeProperty);

    public SparklineControl() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var values = Values;
        if (values is null || values.Count < 2 || Bounds.Width < 6 || Bounds.Height < 4)
            return;

        var strokeBrush = Stroke
            ?? (this.TryFindResource("MopAccent", ActualThemeVariant, out var r) && r is IBrush b ? b : Brushes.OrangeRed);
        var color = strokeBrush is ISolidColorBrush sb ? sb.Color : Color.Parse("#FF5C28");

        var w = Bounds.Width;
        var h = Bounds.Height;
        var padY = 2.0;
        var stepX = w / (values.Count - 1);

        var lineGeo = new StreamGeometry();
        var fillGeo = new StreamGeometry();

        using (var lctx = lineGeo.Open())
        using (var fctx = fillGeo.Open())
        {
            for (var i = 0; i < values.Count; i++)
            {
                var v = Math.Clamp(values[i], 0, 100) / 100.0;
                var x = i * stepX;
                var y = h - padY - v * (h - padY * 2);
                var pt = new Point(x, y);
                if (i == 0)
                {
                    lctx.BeginFigure(pt, false);
                    fctx.BeginFigure(new Point(0, h), true);
                    fctx.LineTo(pt);
                }
                else
                {
                    lctx.LineTo(pt);
                    fctx.LineTo(pt);
                }
            }
            lctx.EndFigure(false);
            fctx.LineTo(new Point(w, h));
            fctx.EndFigure(true);
        }

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(0x45, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(0x00, color.R, color.G, color.B), 1),
            ],
        };
        context.DrawGeometry(fill, null, fillGeo);
        context.DrawGeometry(null, new Pen(new SolidColorBrush(color), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), lineGeo);
    }
}
