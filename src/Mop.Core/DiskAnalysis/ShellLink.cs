using System.Text;

namespace Mop.Core.DiskAnalysis;

/// <summary>
/// .lnk kısayolunun hedef yolunu okur ([MS-SHLLINK]: LinkInfo'daki yerel yol + ortak sonek).
/// Hedefi yerel yol olmayan kısayollar (ağ, "Bu bilgisayar" gibi kabuk öğeleri, uygulamalar) için null.
/// </summary>
public static class ShellLink
{
    private const uint HasLinkTargetIdList = 0x1;
    private const uint HasLinkInfo = 0x2;
    private const uint VolumeIdAndLocalBasePath = 0x1;

    public static string? ReadTarget(byte[] data)
    {
        try
        {
            if (data.Length < 0x4C || BitConverter.ToUInt32(data, 0) != 0x4C)
                return null;
            var flags = BitConverter.ToUInt32(data, 0x14);
            var offset = 0x4C;
            if ((flags & HasLinkTargetIdList) != 0)
                offset += 2 + BitConverter.ToUInt16(data, offset);
            if ((flags & HasLinkInfo) == 0)
                return null;

            var info = offset;
            var headerSize = BitConverter.ToUInt32(data, info + 4);
            var infoFlags = BitConverter.ToUInt32(data, info + 8);
            if ((infoFlags & VolumeIdAndLocalBasePath) == 0)
                return null;
            string basePath, suffix;
            if (headerSize >= 0x24)
            {
                basePath = Unicode(data, info + (int)BitConverter.ToUInt32(data, info + 0x1C));
                suffix = Unicode(data, info + (int)BitConverter.ToUInt32(data, info + 0x20));
            }
            else
            {
                basePath = Ansi(data, info + (int)BitConverter.ToUInt32(data, info + 0x10));
                suffix = Ansi(data, info + (int)BitConverter.ToUInt32(data, info + 0x18));
            }
            var target = basePath + suffix;
            return target.Length > 0 ? target : null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // Bozuk kısayol dosyası.
        }
    }

    private static string Ansi(byte[] data, int start)
    {
        var end = Array.IndexOf(data, (byte)0, start);
        return Encoding.Latin1.GetString(data, start, (end < 0 ? data.Length : end) - start);
    }

    private static string Unicode(byte[] data, int start)
    {
        var end = start;
        while (end + 1 < data.Length && (data[end] != 0 || data[end + 1] != 0))
            end += 2;
        return Encoding.Unicode.GetString(data, start, end - start);
    }
}
