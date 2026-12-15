using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Mop.App.ViewModels;
using Mop.Core.DiskAnalysis;
using Mop.Core.Formatting;
using Mop.Core.Localization;

namespace Mop.App.Controls;

/// <summary>
/// CleanMyMac Space Lens tarzı etkileşimli baloncuk haritası.
/// Tek tık seçer, çift tık klasörse içine girer.
/// </summary>
public sealed class BubbleMapControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<FolderEntry>?> EntriesProperty =
        AvaloniaProperty.Register<BubbleMapControl, IReadOnlyList<FolderEntry>?>(nameof(Entries));

    public static readonly StyledProperty<int> SelectionVersionProperty =
        AvaloniaProperty.Register<BubbleMapControl, int>(nameof(SelectionVersion));

    public event EventHandler<FolderEntry>? EntryToggled;
    public event EventHandler<DiskNode>? DirectoryOpened;
    public event EventHandler<(string Path, long Size)?>? Hovered;
    public event EventHandler<FolderEntry>? ContextMenuRequested;

    private IReadOnlyList<BubbleCircle> _circles = [];
    private Dictionary<string, FolderEntry> _byKey = [];
    private string? _hoveredKey;

    static BubbleMapControl() => AffectsRender<BubbleMapControl>(EntriesProperty, SelectionVersionProperty);

    public IReadOnlyList<FolderEntry>? Entries
    {
        get => GetValue(EntriesProperty);
        set => SetValue(EntriesProperty, value);
    }

    public int SelectionVersion
    {
        get => GetValue(SelectionVersionProperty);
        set => SetValue(SelectionVersionProperty, value);
    }

    private static readonly Typeface IconTypeface = new("Segoe Fluent Icons");
    private static readonly Typeface TextTypeface = new("fonts:Mop#Schibsted Grotesk");
    private static readonly Typeface BoldTypeface = new("fonts:Mop#Schibsted Grotesk", FontStyle.Normal, FontWeight.SemiBold);

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        var bgBrush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.45, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.75, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#1F2E36"), 0),
                new GradientStop(Color.Parse("#141B20"), 1),
            ],
        };
        context.FillRectangle(bgBrush, bounds);

        var entries = Entries;
        if (entries is null || entries.Count == 0)
        {
            _circles = [];
            return;
        }

        _byKey = entries.ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase);
        var items = entries.Select(e => new BubbleItem(e.Path, e.Name, e.Size, e.IsDirectory)).ToList();
        _circles = BubbleLayout.Compute(items, bounds.Width, bounds.Height, maxBubbles: 12, otherLabel: Loc.T("disk.lens.other"));

        foreach (var circle in _circles)
            DrawBubble(context, circle);
    }

    private void DrawBubble(DrawingContext context, BubbleCircle circle)
    {
        var center = new Point(circle.X, circle.Y);
        var r = circle.Radius;
        if (r < 6)
            return;

        _byKey.TryGetValue(circle.Item.Key, out var entry);
        var isSelected = entry?.IsChecked == true;
        var isHovered = string.Equals(_hoveredKey, circle.Item.Key, StringComparison.OrdinalIgnoreCase);

        Color inner, outer, border;
        if (circle.Item.IsOtherGroup)
        {
            inner = Color.Parse("#26343C");
            outer = Color.Parse("#1B252B");
            border = Color.Parse("#3B4D57");
        }
        else if (isSelected)
        {
            inner = Color.Parse("#2B6A68");
            outer = Color.Parse("#1E4246");
            border = Color.Parse("#3DBDB2");
        }
        else if (circle.Item.IsDirectory)
        {
            inner = Color.Parse("#244454");
            outer = Color.Parse("#192B36");
            border = isHovered ? Color.Parse("#5ECAC0") : Color.Parse("#356173");
        }
        else
        {
            inner = Color.Parse("#2B3B45");
            outer = Color.Parse("#1B252C");
            border = isHovered ? Color.Parse("#5ECAC0") : Color.Parse("#3E5461");
        }

        var fill = new RadialGradientBrush
        {
            Center = new RelativePoint(0.35, 0.3, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.35, 0.3, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.85, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.85, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(inner, 0),
                new GradientStop(outer, 1),
            ],
        };

        var penThickness = isSelected ? 3.0 : isHovered ? 2.0 : 1.25;
        context.DrawEllipse(fill, new Pen(new SolidColorBrush(border), penThickness), center, r, r);

        // Yeterince büyük baloncuklarda ikon, ad ve boyut çiz.
        if (r < 26)
            return;

        var iconGlyph = circle.Item.IsOtherGroup ? "\uE712" : circle.Item.IsDirectory ? "\uE8B7" : "\uE8A5";
        var iconSize = Math.Clamp(r * 0.34, 14, 34);
        var iconColor = circle.Item.IsDirectory ? Color.Parse("#5AD2C7") : Color.Parse("#C8D8E0");
        var iconText = new FormattedText(iconGlyph, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, IconTypeface, iconSize, new SolidColorBrush(iconColor));

        var maxTextW = Math.Max(20, r * 1.65);
        var nameSize = Math.Clamp(r * 0.16, 10.5, 13.5);
        var nameText = new FormattedText(circle.Item.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, BoldTypeface, nameSize, Brushes.White)
        {
            MaxTextWidth = maxTextW,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };

        var sizeText = new FormattedText(ByteSize.Format(circle.Item.Size), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TextTypeface, Math.Max(10, nameSize - 1), new SolidColorBrush(Color.Parse("#A7BCC6")))
        {
            MaxTextWidth = maxTextW,
            MaxLineCount = 1,
        };

        var totalH = iconText.Height + 4 + nameText.Height + 2 + sizeText.Height;
        var top = center.Y - totalH / 2.0;

        context.DrawText(iconText, new Point(center.X - iconText.Width / 2.0, top));
        context.DrawText(nameText, new Point(center.X - nameText.Width / 2.0, top + iconText.Height + 4));
        context.DrawText(sizeText, new Point(center.X - sizeText.Width / 2.0, top + iconText.Height + 4 + nameText.Height + 2));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitTest(e.GetPosition(this));
        var newKey = hit?.Item.Key;
        if (!string.Equals(_hoveredKey, newKey, StringComparison.OrdinalIgnoreCase))
        {
            _hoveredKey = newKey;
            InvalidateVisual();
        }
        Cursor = hit is not null ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        Hovered?.Invoke(this, hit is null ? null : (hit.Item.IsOtherGroup ? hit.Item.Name : hit.Item.Key, hit.Item.Size));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoveredKey is not null)
        {
            _hoveredKey = null;
            InvalidateVisual();
        }
        Hovered?.Invoke(this, null);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var props = e.GetCurrentPoint(this).Properties;
        var hit = HitTest(e.GetPosition(this));
        if (hit is null || hit.Item.IsOtherGroup || !_byKey.TryGetValue(hit.Item.Key, out var entry))
            return;

        if (props.IsRightButtonPressed)
        {
            e.Handled = true;
            ContextMenuRequested?.Invoke(this, entry);
            return;
        }

        if (!props.IsLeftButtonPressed)
            return;

        if (e.ClickCount >= 2 && entry.Directory is { } dir)
            DirectoryOpened?.Invoke(this, dir);
        else
            EntryToggled?.Invoke(this, entry);
    }

    private BubbleCircle? HitTest(Point p)
    {
        for (var i = _circles.Count - 1; i >= 0; i--)
        {
            var c = _circles[i];
            var dx = p.X - c.X;
            var dy = p.Y - c.Y;
            if (dx * dx + dy * dy <= c.Radius * c.Radius)
                return c;
        }
        return null;
    }
}
