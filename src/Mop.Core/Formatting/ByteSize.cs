using System.Globalization;
using Mop.Core.Localization;

namespace Mop.Core.Formatting;

/// <summary>Boyut ve sayıları arayüz diline göre yazar: Türkçede "3,4 GB", İngilizcede "3.4 GB".</summary>
public static class ByteSize
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static CultureInfo Culture => Loc.Language == "tr" ? CultureInfo.GetCultureInfo("tr-TR") : CultureInfo.GetCultureInfo("en-US");

    public static string Format(long bytes)
    {
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        var number = unit == 0 || value >= 100 ? value.ToString("N0", Culture) : value.ToString("N1", Culture);
        return $"{number} {Units[unit]}";
    }

    public static string Count(long count) => count.ToString("N0", Culture);
}
