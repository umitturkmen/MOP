using Mop.Core.DiskAnalysis;
using Xunit;

namespace Mop.Tests.DiskAnalysis;

public sealed class BubbleLayoutTests
{
    [Fact]
    public void Compute_places_non_overlapping_bubbles_inside_bounds()
    {
        var items = new[]
        {
            new BubbleItem("a", "Big.zip", 50_000, false),
            new BubbleItem("b", "Docs", 12_000, true),
            new BubbleItem("c", "Photos", 10_000, true),
            new BubbleItem("d", "Video.mp4", 4_000, false),
            new BubbleItem("e", "Audio.wav", 1_000, false),
        };

        var circles = BubbleLayout.Compute(items, width: 700, height: 500);

        Assert.Equal(5, circles.Count);
        // Hepsi kapsayıcı kutu içinde olmalı
        foreach (var c in circles)
        {
            Assert.True(c.Radius > 0);
            Assert.True(c.X - c.Radius >= 0);
            Assert.True(c.Y - c.Radius >= 0);
            Assert.True(c.X + c.Radius <= 700.5);
            Assert.True(c.Y + c.Radius <= 500.5);
        }
        // Çakışma olmamalı
        for (var i = 0; i < circles.Count; i++)
        {
            for (var j = i + 1; j < circles.Count; j++)
            {
                var dx = circles[i].X - circles[j].X;
                var dy = circles[i].Y - circles[j].Y;
                var dist = Math.Sqrt(dx * dx + dy * dy);
                Assert.True(dist >= circles[i].Radius + circles[j].Radius - 0.5);
            }
        }
    }

    [Fact]
    public void Compute_groups_overflow_items_into_other_bubble()
    {
        var items = Enumerable.Range(1, 20)
            .Select(i => new BubbleItem($"f{i}", $"File{i}", 1000L * (21 - i), false))
            .ToList();

        var circles = BubbleLayout.Compute(items, 800, 600, maxBubbles: 8, otherLabel: "Diğer öğeler");

        Assert.Equal(8, circles.Count);
        Assert.Contains(circles, c => c.Item.IsOtherGroup && c.Item.Name == "Diğer öğeler");
    }
}
