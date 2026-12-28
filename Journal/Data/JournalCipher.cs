using System.Security.Cryptography;
using System.Text;

namespace Journal.Data;

/// <summary>AES-256-GCM. A sealed value holds the nonce, the tag and the encrypted bytes, in that order.</summary>
public static class JournalCipher
{
    public const int KeySize = 32;
    public const int SaltSize = 16;
    public const int Iterations = 600_000;
    private const int MaxIterations = 10_000_000;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeySize);
    public static byte[] NewSalt() => RandomNumberGenerator.GetBytes(SaltSize);

    /// <summary>Slow on purpose, so guessing passwords takes long. Runs off the UI thread.</summary>
    public static Task<byte[]> DeriveKeyAsync(string password, byte[] salt, int iterations) =>
        iterations is < 1 or > MaxIterations
            ? throw new CryptographicException("The number of iterations isn't valid.")
            : Task.Run(() => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, KeySize));

    /// <param name="purpose">What the value is for. It only opens with the same purpose, so values can't be swapped.</param>
    public static byte[] Seal(byte[] key, byte[] plain, string purpose)
    {
        var result = new byte[NonceSize + TagSize + plain.Length];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plain, result.AsSpan(NonceSize + TagSize), result.AsSpan(NonceSize, TagSize), Encoding.UTF8.GetBytes(purpose));
        return result;
    }

    /// <summary>Throws <see cref="CryptographicException"/> when the key is wrong or the value was changed.</summary>
    public static byte[] Open(byte[] key, byte[] value, string purpose)
    {
        if (value.Length < NonceSize + TagSize)
            throw new CryptographicException("The encrypted value is too short.");
        var plain = new byte[value.Length - NonceSize - TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(value.AsSpan(0, NonceSize), value.AsSpan(NonceSize + TagSize), value.AsSpan(NonceSize, TagSize), plain, Encoding.UTF8.GetBytes(purpose));
        return plain;
    }

    /// <summary>Like <see cref="Open"/>, but returns null when the key is wrong.</summary>
    public static byte[]? TryOpen(byte[] key, byte[] value, string purpose)
    {
        try
        {
            return Open(key, value, purpose);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
