namespace Mop.Core.DiskAnalysis;

public sealed record BubbleItem(string Key, string Name, long Size, bool IsDirectory, bool IsOtherGroup = false);

public sealed record BubbleCircle(BubbleItem Item, double X, double Y, double Radius);

/// <summary>
/// CleanMyMac Space Lens tarzı dairesel baloncuk paketleme yerleşimi.
/// En büyük öğeleri alanla orantılı daireler olarak çakışmasız biçimde merkeze yerleştirir.
/// </summary>
public static class BubbleLayout
{
    public static IReadOnlyList<BubbleCircle> Compute(
        IReadOnlyList<BubbleItem> items,
        double width,
        double height,
        int maxBubbles = 12,
        string otherLabel = "Other items",
        double padding = 10)
    {
        if (items.Count == 0 || width < 40 || height < 40)
            return [];

        var positive = items.Where(i => i.Size > 0).OrderByDescending(i => i.Size).ToList();
        if (positive.Count == 0)
            return [];

        var visible = new List<BubbleItem>(Math.Min(positive.Count, maxBubbles + 1));
        if (positive.Count <= maxBubbles)
        {
            visible.AddRange(positive);
        }
        else
        {
            visible.AddRange(positive.Take(maxBubbles - 1));
            var restSize = positive.Skip(maxBubbles - 1).Sum(x => x.Size);
            if (restSize > 0)
                visible.Add(new BubbleItem("__other__", otherLabel, restSize, IsDirectory: false, IsOtherGroup: true));
        }

        // Karekök ölçekli ham yarıçaplar (okunabilir alt sınır ile).
        var maxSqrt = Math.Sqrt(visible[0].Size);
        const double baseMaxRadius = 100.0;
        const double minRadius = 38.0;
        var radii = visible.Select(v =>
        {
            var ratio = maxSqrt > 0 ? Math.Sqrt(v.Size) / maxSqrt : 1.0;
            return Math.Max(minRadius, baseMaxRadius * ratio);
        }).ToArray();

        // Spiral yerleşim: ilk daire (0,0), sonrakiler çakışmayan en yakın konuma.
        var placed = new List<(double X, double Y, double R)>(visible.Count)
        {
            (0, 0, radii[0]),
        };

        var goldenAngle = Math.PI * (3.0 - Math.Sqrt(5.0));
        for (var i = 1; i < visible.Count; i++)
        {
            var r = radii[i];
            var startDist = radii[0] + r + padding;
            var angle = i * goldenAngle;
            var dist = startDist;
            double bestX = 0, bestY = 0;

            for (var step = 0; step < 800; step++)
            {
                var cx = Math.Cos(angle) * dist;
                var cy = Math.Sin(angle) * dist;
                var overlaps = false;
                for (var j = 0; j < placed.Count; j++)
                {
                    var dx = cx - placed[j].X;
                    var dy = cy - placed[j].Y;
                    var minDist = r + placed[j].R + padding;
                    if (dx * dx + dy * dy < minDist * minDist)
                    {
                        overlaps = true;
                        break;
                    }
                }
                if (!overlaps)
                {
                    bestX = cx;
                    bestY = cy;
                    break;
                }
                angle += 0.35;
                dist += 1.6;
            }
            placed.Add((bestX, bestY, r));
        }

        // Sınırlayıcı kutuyu hesapla ve hedef alana ortalayıp ölçekle.
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var (x, y, r) in placed)
        {
            if (x - r < minX) minX = x - r;
            if (y - r < minY) minY = y - r;
            if (x + r > maxX) maxX = x + r;
            if (y + r > maxY) maxY = y + r;
        }

        var boxW = Math.Max(1, maxX - minX);
        var boxH = Math.Max(1, maxY - minY);
        var margin = 18.0;
        var availW = Math.Max(10, width - margin * 2);
        var availH = Math.Max(10, height - margin * 2);
        var scale = Math.Min(availW / boxW, availH / boxH);
        var offsetX = (width - boxW * scale) / 2.0 - minX * scale;
        var offsetY = (height - boxH * scale) / 2.0 - minY * scale;

        var result = new List<BubbleCircle>(visible.Count);
        for (var i = 0; i < visible.Count; i++)
        {
            var (x, y, r) = placed[i];
            result.Add(new BubbleCircle(visible[i], x * scale + offsetX, y * scale + offsetY, r * scale));
        }
        return result;
    }
}
