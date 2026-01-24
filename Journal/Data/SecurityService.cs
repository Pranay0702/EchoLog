using System.Security.Cryptography;
using Journal.Models;

namespace Journal.Data;

public sealed class SecurityService
{
    private const int SaltSizeBytes = 16;
    private const int KeySizeBytes = 32;

    private readonly AppDatabase _db;

    public SecurityService(AppDatabase db)
    {
        _db = db;
    }

    public async Task<UserSettings> GetSettingsAsync() => await _db.GetSettingsAsync();

    public async Task<bool> HasPinAsync()
    {
        var settings = await _db.GetSettingsAsync();
        return !string.IsNullOrWhiteSpace(settings.PinHashBase64) &&
               !string.IsNullOrWhiteSpace(settings.PinSaltBase64);
    }

    public async Task SetLockEnabledAsync(bool enabled)
    {
        var settings = await _db.GetSettingsAsync();
        settings.LockEnabled = enabled;
        await _db.UpsertSettingsAsync(settings);
    }

    public async Task SetPinAsync(string pin, int? iterations = null)
    {
        if (string.IsNullOrWhiteSpace(pin) || pin.Length < 4)
            throw new ArgumentException("PIN must be at least 4 digits/characters.", nameof(pin));

        var iters = iterations ?? 120_000;

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = HashPin(pin, salt, iters);

        var settings = await _db.GetSettingsAsync();
        settings.PinSaltBase64 = Convert.ToBase64String(salt);
        settings.PinHashBase64 = Convert.ToBase64String(hash);
        settings.PinIterations = iters;
        settings.LockEnabled = true;

        await _db.UpsertSettingsAsync(settings);
    }

    public async Task ClearPinAsync()
    {
        var settings = await _db.GetSettingsAsync();
        settings.PinSaltBase64 = null;
        settings.PinHashBase64 = null;
        settings.LockEnabled = false;
        await _db.UpsertSettingsAsync(settings);
    }

    public async Task<bool> VerifyPinAsync(string pin)
    {
        var settings = await _db.GetSettingsAsync();
        if (string.IsNullOrWhiteSpace(settings.PinSaltBase64) ||
            string.IsNullOrWhiteSpace(settings.PinHashBase64))
            return true; // no pin set

        var salt = Convert.FromBase64String(settings.PinSaltBase64);
        var expected = Convert.FromBase64String(settings.PinHashBase64);
        var actual = HashPin(pin, salt, settings.PinIterations);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private static byte[] HashPin(string pin, byte[] salt, int iterations)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            password: pin,
            salt: salt,
            iterations: iterations,
            hashAlgorithm: HashAlgorithmName.SHA256,
            outputLength: KeySizeBytes);
    }
}