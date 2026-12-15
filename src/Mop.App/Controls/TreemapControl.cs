using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Mop.Core.DiskAnalysis;

namespace Mop.App.Controls;

/// <summary>
/// Klasörün içeriğini squarified treemap olarak çizer (WinDirStat'ın görünümü). Renk dosya türünü,
/// alan boyutu gösterir. Klasörler, kutusu yeterince büyükse kendi içeriğiyle bölünür.
/// </summary>
public sealed class TreemapControl : Control
{
    public static readonly StyledProperty<DiskNode?> NodeProperty =
        AvaloniaProperty.Register<TreemapControl, DiskNode?>(nameof(Node));

    /// <summary>Klasör kutusuna tıklanınca o klasör açılır.</summary>
    public event EventHandler<DiskNode>? DirectoryOpened;

    /// <summary>İmleç altındaki öğenin yolu ve boyutu.</summary>
    public event EventHandler<(string Path, long Size)?>? Hovered;

    /// <summary>Sağ tıklanan öğe için bağlam menüsü isteği.</summary>
    public event EventHandler<(string Path, long Size, DiskNode? Directory)>? ContextMenuRequested;

    // Piksel sınırına kadar iç içe çizilir; böylece derindeki dosyalar da rengini gösterir.
    private const double MinSide = 2;
    private const double NestMin = 8;
    private readonly List<(Rect Rect, string Path, long Size, DiskNode? Directory)> _hits = [];
    private Size _laidOutFor;

    static TreemapControl() => AffectsRender<TreemapControl>(NodeProperty);

    public DiskNode? Node
    {
        get => GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        _hits.Clear();
        _laidOutFor = Bounds.Size;
        var background = this.TryFindResource("MopSidebar", ActualThemeVariant, out var bg) && bg is IBrush b ? b : Brushes.Transparent;
        context.FillRectangle(background, new Rect(Bounds.Size));
        if (Node is not { Size: > 0 } node)
            return;
        DrawDirectory(context, node, new Rect(Bounds.Size).Deflate(1), depth: 0);
    }

    private void DrawDirectory(DrawingContext context, DiskNode node, Rect area, int depth)
    {
        var items = node.Directories.Where(d => d.Size > 0).Select(d => (Weight: (double)d.Size, Dir: (DiskNode?)d, File: default(DiskFile)))
            .Concat(node.Files.Where(f => f.Size > 0).Select(f => (Weight: (double)f.Size, Dir: (DiskNode?)null, File: f)))
            .OrderByDescending(i => i.Weight)
            .ToList();
        if (items.Count == 0)
            return;

        var rects = TreemapLayout.Layout(items.Select(i => i.Weight).ToList(), new TreemapRect(area.X, area.Y, area.Width, area.Height));
        for (var i = 0; i < items.Count; i++)
        {
            var r = rects[i];
            if (r.Width < MinSide || r.Height < MinSide)
                continue; // Çok küçük: üst kutunun rengi içinde kalır.
            var rect = new Rect(r.X, r.Y, r.Width, r.Height);
            var (_, dir, file) = items[i];

            if (dir is not null)
            {
                _hits.Add((rect, dir.FullPath, dir.Size, dir));
                if (depth < 64 && rect.Width > NestMin && rect.Height > NestMin)
                {
                    // Zemin gri: çizilemeyecek kadar küçük dosyalar siyah boşluk değil nötr ton bırakır.
                    context.FillRectangle(FolderBrush, rect);
                    DrawDirectory(context, dir, rect.Deflate(depth < 2 ? 1.5 : 0.5), depth + 1);
                }
                else
                {
                    context.FillRectangle(FolderBrush, rect.Deflate(0.5));
                }
            }
            else
            {
                var path = Path.Combine(node.FullPath, file.Name);
                _hits.Add((rect, path, file.Size, null));
                context.FillRectangle(FileTypes.BrushFor(file.Name), rect.Deflate(0.5));
            }
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var hit = HitTest(e.GetPosition(this));
        Hovered?.Invoke(this, hit is { } h ? (h.Path, h.Size) : null);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Hovered?.Invoke(this, null);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var props = e.GetCurrentPoint(this).Properties;
        var point = e.GetPosition(this);

        if (props.IsRightButtonPressed)
        {
            var hit = HitTestFull(point);
            if (hit is { } h)
            {
                e.Handled = true;
                ContextMenuRequested?.Invoke(this, h);
            }
            return;
        }

        if (!props.IsLeftButtonPressed)
            return;

        // Tıklanan noktadaki en üst seviye klasörü aç (bir seviye derine iner).
        var top = _hits.FirstOrDefault(h => h.Directory?.Parent == Node && h.Rect.Contains(point));
        if (top.Directory is not null)
            DirectoryOpened?.Invoke(this, top.Directory);
    }

    private (string Path, long Size)? HitTest(Point point)
    {
        var full = HitTestFull(point);
        return full is { } h ? (h.Path, h.Size) : null;
    }

    private (string Path, long Size, DiskNode? Directory)? HitTestFull(Point point)
    {
        if (_laidOutFor != Bounds.Size)
            return null;
        // Listenin sonundakiler en derindedir; en ayrıntılı öğeyi döndür.
        for (var i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].Rect.Contains(point))
                return (_hits[i].Path, _hits[i].Size, _hits[i].Directory);
        }
        return null;
    }

    private static readonly IBrush FolderBrush = new ImmutableSolidColorBrush(Color.Parse("#46545B"));
}

/// <summary>Dosya türlerinin renkleri; türlerin kendisi çekirdekteki FileTypeGroups'tadır.</summary>
public static class FileTypes
{
    public static readonly IReadOnlyDictionary<string, Color> Colors = new Dictionary<string, Color>
    {
        ["video"] = Color.Parse("#4C7FD9"),
        ["image"] = Color.Parse("#3AA6A0"),
        ["audio"] = Color.Parse("#9B6BD3"),
        ["archive"] = Color.Parse("#D9A441"),
        ["document"] = Color.Parse("#6BAF5B"),
        ["program"] = Color.Parse("#D9734C"),
        ["code"] = Color.Parse("#C76B98"),
        ["other"] = Color.Parse("#7C8A91"),
    };

    private static readonly Dictionary<string, IBrush> Brushes =
        Colors.ToDictionary(kv => kv.Key, kv => (IBrush)new ImmutableSolidColorBrush(kv.Value));

    public static IBrush BrushFor(string fileName) => Brushes[FileTypeGroups.Of(fileName)];
}
