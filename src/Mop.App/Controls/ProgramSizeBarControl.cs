using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Mop.Core.DiskAnalysis;
using Mop.Core.Programs;

namespace Mop.App.Controls;

/// <summary>
/// BCU (Bulk Crap Uninstaller) alt şeridi gibi programların disk kullanımını orantılı renkli bloklarla gösterir.
/// </summary>
public sealed class ProgramSizeBarControl : Control
{
    public static readonly StyledProperty<IReadOnlyList<InstalledApp>?> AppsProperty =
        AvaloniaProperty.Register<ProgramSizeBarControl, IReadOnlyList<InstalledApp>?>(nameof(Apps));

    public event EventHandler<InstalledApp?>? Hovered;
    public event EventHandler<InstalledApp>? AppClicked;

    private readonly List<(Rect Rect, InstalledApp App)> _blocks = [];
    private string? _hoveredId;

    static ProgramSizeBarControl() => AffectsRender<ProgramSizeBarControl>(AppsProperty);

    public IReadOnlyList<InstalledApp>? Apps
    {
        get => GetValue(AppsProperty);
        set => SetValue(AppsProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        _blocks.Clear();
        var bounds = new Rect(Bounds.Size);
        var bg = this.TryFindResource("MopSidebar", ActualThemeVariant, out var r) && r is IBrush b ? b : Brushes.Transparent;
        context.FillRectangle(bg, bounds);

        var sized = (Apps ?? [])
            .Where(a => a.SizeBytes is > 0)
            .OrderByDescending(a => a.SizeBytes!.Value)
            .Take(80)
            .ToList();
        if (sized.Count == 0 || bounds.Width < 4 || bounds.Height < 4)
            return;

        var rects = TreemapLayout.Layout(sized.Select(a => (double)a.SizeBytes!.Value).ToList(), new TreemapRect(1, 1, bounds.Width - 2, bounds.Height - 2)).ToList();
        var borderPen = new Pen(new SolidColorBrush(Color.Parse("#2B373D")), 1);
        var hoverPen = new Pen(new SolidColorBrush(Color.Parse("#3DBDB2")), 2);

        for (var i = 0; i < sized.Count && i < rects.Count; i++)
        {
            var rr = rects[i];
            if (rr.Width < 2 || rr.Height < 2)
                continue;
            var rect = new Rect(rr.X, rr.Y, rr.Width, rr.Height);
            var app = sized[i];
            _blocks.Add((rect, app));

            var fill = BrushFor(app);
            var isHover = string.Equals(_hoveredId, app.Id, StringComparison.Ordinal);
            context.DrawRectangle(fill, isHover ? hoverPen : borderPen, rect);
        }
    }

    private static IBrush BrushFor(InstalledApp app)
    {
        if (app.HasMissingUninstaller || app.IsUnregistered)
            return new SolidColorBrush(Color.Parse("#D98A7C"));
        if (app.Source is AppSource.Store or AppSource.Steam or AppSource.Scoop or AppSource.Chocolatey or AppSource.Pip or AppSource.Npm)
            return new SolidColorBrush(Color.Parse("#72B6C9"));
        if (app.Certificate == CertificateStatus.Verified)
            return new SolidColorBrush(Color.Parse("#7FC49B"));
        return new SolidColorBrush(Color.Parse("#8C9BA3"));
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitTest(e.GetPosition(this));
        var id = hit?.Id;
        if (id != _hoveredId)
        {
            _hoveredId = id;
            InvalidateVisual();
        }
        Cursor = hit is not null ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        Hovered?.Invoke(this, hit);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoveredId is not null)
        {
            _hoveredId = null;
            InvalidateVisual();
        }
        Hovered?.Invoke(this, null);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (HitTest(e.GetPosition(this)) is { } app)
            AppClicked?.Invoke(this, app);
    }

    private InstalledApp? HitTest(Point p)
    {
        for (var i = _blocks.Count - 1; i >= 0; i--)
        {
            if (_blocks[i].Rect.Contains(p))
                return _blocks[i].App;
        }
        return null;
    }
}
