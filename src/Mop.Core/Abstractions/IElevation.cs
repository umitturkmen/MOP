namespace Mop.Core.Abstractions;

/// <summary>
/// Yönetici yetkisi gereken işleri ayrı bir süreçte çalıştırır.
/// Arayüz normal kullanıcı olarak kalır; sadece o iş için yetki istenir.
/// </summary>
public interface IElevation
{
    bool IsElevated { get; }

    /// <summary>Komutu yetkili süreçte çalıştırır ve çıkış kodunu döndürür.</summary>
    /// <exception cref="OperationCanceledException">Kullanıcı yetki istemini reddetti.</exception>
    Task<int> RunElevatedAsync(string command, IReadOnlyList<string> arguments, CancellationToken cancellationToken = default);
}

/// <summary>Yetkili süreçte çalışabilen komutlar ve çıkış kodları.</summary>
public static class ElevatedCommand
{
    public const string Switch = "--elevated";
    public const string SelfTest = "selftest";

    public const int Ok = 0;
    public const int UnknownCommand = 64;
    public const int NotElevated = 65;
    public const int Failed = 70;
}
