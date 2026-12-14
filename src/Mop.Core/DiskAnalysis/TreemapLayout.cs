namespace Mop.Core.DiskAnalysis;

public readonly record struct TreemapRect(double X, double Y, double Width, double Height)
{
    public double Area => Width * Height;
}

/// <summary>
/// Squarified treemap (Bruls, Huizing, van Wijk 2000): kutuları olabildiğince kareye yakın tutar,
/// böylece küçük dosyalar da tıklanabilir kalır. WinDirStat'ın kullandığı yerleşimle aynı ailedendir.
/// </summary>
public static class TreemapLayout
{
    /// <param name="weights">Büyükten küçüğe sıralı, pozitif ağırlıklar.</param>
    /// <returns>Her ağırlık için aynı sırada bir dikdörtgen.</returns>
    public static TreemapRect[] Layout(IReadOnlyList<double> weights, TreemapRect bounds)
    {
        var result = new TreemapRect[weights.Count];
        var total = weights.Sum();
        if (weights.Count == 0 || total <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            return result;

        // Ağırlıkları alana çevir.
        var scale = bounds.Area / total;
        var areas = weights.Select(w => w * scale).ToArray();

        var rect = bounds;
        var start = 0;
        while (start < areas.Length)
        {
            var side = Math.Min(rect.Width, rect.Height);
            var end = start + 1;
            var best = Worst(areas, start, end, side);
            while (end < areas.Length)
            {
                var next = Worst(areas, start, end + 1, side);
                if (next > best)
                    break;
                best = next;
                end++;
            }
            rect = PlaceRow(areas, start, end, rect, result);
            start = end;
        }
        return result;
    }

    /// <summary>Satırdaki en kötü en-boy oranı (1 = kare).</summary>
    private static double Worst(double[] areas, int start, int end, double side)
    {
        double sum = 0, max = 0, min = double.MaxValue;
        for (var i = start; i < end; i++)
        {
            sum += areas[i];
            max = Math.Max(max, areas[i]);
            min = Math.Min(min, areas[i]);
        }
        if (sum <= 0 || min <= 0)
            return double.MaxValue;
        var s2 = side * side;
        var sum2 = sum * sum;
        return Math.Max(s2 * max / sum2, sum2 / (s2 * min));
    }

    /// <summary>Satırı kısa kenar boyunca yerleştirir, kalan dikdörtgeni döndürür.</summary>
    private static TreemapRect PlaceRow(double[] areas, int start, int end, TreemapRect rect, TreemapRect[] result)
    {
        double sum = 0;
        for (var i = start; i < end; i++)
            sum += areas[i];

        if (rect.Width >= rect.Height)
        {
            // Sol tarafa dikey bir şerit.
            var stripWidth = rect.Height > 0 ? sum / rect.Height : 0;
            var y = rect.Y;
            for (var i = start; i < end; i++)
            {
                var h = stripWidth > 0 ? areas[i] / stripWidth : 0;
                result[i] = new TreemapRect(rect.X, y, stripWidth, h);
                y += h;
            }
            return new TreemapRect(rect.X + stripWidth, rect.Y, Math.Max(0, rect.Width - stripWidth), rect.Height);
        }
        else
        {
            // Üste yatay bir şerit.
            var stripHeight = rect.Width > 0 ? sum / rect.Width : 0;
            var x = rect.X;
            for (var i = start; i < end; i++)
            {
                var w = stripHeight > 0 ? areas[i] / stripHeight : 0;
                result[i] = new TreemapRect(x, rect.Y, w, stripHeight);
                x += w;
            }
            return new TreemapRect(rect.X, rect.Y + stripHeight, rect.Width, Math.Max(0, rect.Height - stripHeight));
        }
    }
}
