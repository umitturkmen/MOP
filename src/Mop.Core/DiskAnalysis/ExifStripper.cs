namespace Mop.Core.DiskAnalysis;

/// <summary>
/// JPEG fotoğraflardan EXIF (kamera, GPS konum), XMP, IPTC ve yorum segmentlerini
/// görüntüyü yeniden sıkıştırmadan (kayıpsız) tespit eder ve temizler.
/// </summary>
public static class ExifStripper
{
    public static bool HasMetadata(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            return HasMetadata(fs);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool HasMetadata(Stream stream)
    {
        if (!TryReadSoi(stream))
            return false;

        while (TryReadMarker(stream, out var marker))
        {
            if (marker == 0xDA || marker == 0xD9) // SOS veya EOI
                return false;
            if (IsStandaloneMarker(marker))
                continue;
            if (!TryReadSegmentLength(stream, out var payloadLen))
                return false;
            if (IsMetadataMarker(marker))
                return true;
            if (!SkipBytes(stream, payloadLen))
                return false;
        }
        return false;
    }

    /// <summary>Kayıpsız olarak JPEG'den EXIF/XMP/IPTC/COM segmentlerini çıkarır. Değişiklik yapıldıysa true döner.</summary>
    public static bool StripJpeg(Stream input, Stream output)
    {
        if (!TryReadSoi(input))
            return false;

        output.WriteByte(0xFF);
        output.WriteByte(0xD8);

        var removedAny = false;
        while (TryReadMarker(input, out var marker))
        {
            if (marker == 0xDA) // Start of Scan: geri kalanın tamamını olduğu gibi kopyala.
            {
                output.WriteByte(0xFF);
                output.WriteByte(marker);
                input.CopyTo(output);
                return removedAny;
            }
            if (marker == 0xD9) // EOI
            {
                output.WriteByte(0xFF);
                output.WriteByte(marker);
                return removedAny;
            }
            if (IsStandaloneMarker(marker))
            {
                output.WriteByte(0xFF);
                output.WriteByte(marker);
                continue;
            }
            if (!TryReadSegmentLength(input, out var payloadLen))
                return false;

            if (IsMetadataMarker(marker))
            {
                if (!SkipBytes(input, payloadLen))
                    return false;
                removedAny = true;
            }
            else
            {
                output.WriteByte(0xFF);
                output.WriteByte(marker);
                var rawLen = payloadLen + 2;
                output.WriteByte((byte)(rawLen >> 8));
                output.WriteByte((byte)(rawLen & 0xFF));
                if (!CopyExact(input, output, payloadLen))
                    return false;
            }
        }
        return removedAny;
    }

    public static bool StripFileInPlace(string path)
    {
        var temp = path + ".mop-exif.tmp";
        try
        {
            bool changed;
            using (var input = File.OpenRead(path))
            using (var output = File.Create(temp))
            {
                changed = StripJpeg(input, output);
            }

            if (!changed)
            {
                File.Delete(temp);
                return false;
            }

            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(temp); } catch { }
            return false;
        }
    }

    private static bool TryReadSoi(Stream s) => s.ReadByte() == 0xFF && s.ReadByte() == 0xD8;

    private static bool TryReadMarker(Stream s, out byte marker)
    {
        marker = 0;
        var b = s.ReadByte();
        if (b < 0)
            return false;
        while (b != 0xFF)
        {
            b = s.ReadByte();
            if (b < 0)
                return false;
        }
        do
        {
            b = s.ReadByte();
            if (b < 0)
                return false;
        } while (b == 0xFF);

        marker = (byte)b;
        return true;
    }

    private static bool IsStandaloneMarker(byte marker) => marker is 0x01 or (>= 0xD0 and <= 0xD8);

    /// <summary>APP1 (EXIF/GPS/XMP), APP13 (IPTC/Photoshop), COM (yorum) temizlenir; APP0 (JFIF) ve APP2 (ICC) korunur.</summary>
    private static bool IsMetadataMarker(byte marker) => marker is 0xE1 or 0xED or 0xFE;

    private static bool TryReadSegmentLength(Stream s, out int payloadLen)
    {
        payloadLen = 0;
        var hi = s.ReadByte();
        var lo = s.ReadByte();
        if (hi < 0 || lo < 0)
            return false;
        var total = (hi << 8) | lo;
        if (total < 2)
            return false;
        payloadLen = total - 2;
        return true;
    }

    private static bool SkipBytes(Stream s, int count)
    {
        if (s.CanSeek)
        {
            if (s.Position + count > s.Length)
                return false;
            s.Seek(count, SeekOrigin.Current);
            return true;
        }
        var buf = new byte[Math.Min(count, 4096)];
        var remaining = count;
        while (remaining > 0)
        {
            var read = s.Read(buf, 0, Math.Min(buf.Length, remaining));
            if (read <= 0)
                return false;
            remaining -= read;
        }
        return true;
    }

    private static bool CopyExact(Stream input, Stream output, int count)
    {
        var buf = new byte[Math.Min(count, 8192)];
        var remaining = count;
        while (remaining > 0)
        {
            var read = input.Read(buf, 0, Math.Min(buf.Length, remaining));
            if (read <= 0)
                return false;
            output.Write(buf, 0, read);
            remaining -= read;
        }
        return true;
    }
}
