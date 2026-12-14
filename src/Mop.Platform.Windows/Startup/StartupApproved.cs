namespace Mop.Platform.Windows.Startup;

/// <summary>
/// Görev Yöneticisi'nin başlangıç öğelerini kapatırken yazdığı ikili değer:
/// ilk bayt çiftse açık (02), tekse kapalı (03); kapalıyken 4–11. baytlar kapatılma zamanıdır (FILETIME).
/// </summary>
public static class StartupApproved
{
    public static bool IsEnabled(byte[]? value) => value is not { Length: > 0 } || (value[0] & 1) == 0;

    public static byte[] Encode(bool enabled, DateTime nowUtc)
    {
        var value = new byte[12];
        value[0] = enabled ? (byte)0x02 : (byte)0x03;
        if (!enabled)
            BitConverter.GetBytes(nowUtc.ToFileTimeUtc()).CopyTo(value, 4);
        return value;
    }
}
