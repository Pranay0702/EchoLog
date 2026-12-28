using System.Security.Cryptography;
using Journal.Models;

namespace Journal.Data;

/// <summary>The PIN is stored as a salted PBKDF2 hash. Repeated wrong guesses have to wait longer each time.</summary>
public sealed class SecurityService(AppDatabase db, TimeProvider? time = null)
{
    private const int SaltSizeBytes = 16;
    private const int KeySizeBytes = 32;
    private const int Iterations = 120_000;
    private const int FreeAttempts = 5;
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(15);

    public const int MinPinLength = 4;
    public const int MaxPinLength = 8;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Whether the PIN was right, and how long to wait before the next guess.</summary>
    public readonly record struct PinCheck(bool Ok, TimeSpan Wait)
    {
        public string? Error => Ok ? null
            : Wait <= TimeSpan.Zero ? "That PIN isn't right."
            : Wait.TotalSeconds <= 90 ? $"Too many wrong PINs. Try again in {Math.Ceiling(Wait.TotalSeconds):N0} seconds."
            : $"Too many wrong PINs. Try again in {Math.Ceiling(Wait.TotalMinutes):N0} minutes.";
    }

    public async Task<bool> HasPinAsync()
    {
        var settings = await db.GetSettingsAsync();
        return HasPin(settings);
    }

    public Task SetLockEnabledAsync(bool enabled) => db.UpdateSettingsAsync(s => s.LockEnabled = enabled);

    /// <summary>What's wrong with a new PIN, or null when it's fine.</summary>
    public static string? Problem(string pin) =>
        pin.Length is < MinPinLength or > MaxPinLength || !pin.All(char.IsAsciiDigit)
            ? $"Use {MinPinLength} to {MaxPinLength} digits."
        : pin.Distinct().Count() == 1 || pin.Zip(pin.Skip(1), (a, b) => b - a).Distinct().ToList() is [1 or -1]
            ? "That PIN is too easy to guess. Avoid repeats like 1111 and runs like 1234."
        : null;

    public async Task SetPinAsync(string pin)
    {
        if (Problem(pin) is { } problem)
            throw new ArgumentException(problem);

        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = HashPin(pin, salt, Iterations);
        await db.UpdateSettingsAsync(s =>
        {
            s.PinSaltBase64 = Convert.ToBase64String(salt);
            s.PinHashBase64 = Convert.ToBase64String(hash);
            s.PinIterations = Iterations;
            s.LockEnabled = true;
        });
    }

    public Task ClearPinAsync() => db.UpdateSettingsAsync(s =>
    {
        s.PinSaltBase64 = s.PinHashBase64 = null;
        s.LockEnabled = false;
    });

    public async Task<PinCheck> VerifyPinAsync(string pin)
    {
        var settings = await db.GetSettingsAsync();
        if (!HasPin(settings))
            return new(true, default);

        var now = _time.GetUtcNow().UtcDateTime;
        if (settings.PinBlockedUntil is { } until && until > now)
            // Never longer than the maximum, in case the clock was moved back.
            return new(false, until - now < MaxWait ? until - now : MaxWait);

        var salt = Convert.FromBase64String(settings.PinSaltBase64!);
        var expected = Convert.FromBase64String(settings.PinHashBase64!);
        var ok = CryptographicOperations.FixedTimeEquals(HashPin(pin, salt, settings.PinIterations), expected);

        if (ok)
        {
            if (settings.FailedPinAttempts > 0)
                await db.UpdateSettingsAsync(s => (s.FailedPinAttempts, s.PinBlockedUntil) = (0, null));
            return new(true, default);
        }

        var wait = TimeSpan.Zero;
        await db.UpdateSettingsAsync(s =>
        {
            s.FailedPinAttempts++;
            if (s.FailedPinAttempts < FreeAttempts)
                return;
            // 30 seconds, then doubling.
            var seconds = 30 * Math.Pow(2, Math.Min(s.FailedPinAttempts - FreeAttempts, 10));
            wait = TimeSpan.FromSeconds(Math.Min(seconds, MaxWait.TotalSeconds));
            s.PinBlockedUntil = now + wait;
        });
        return new(false, wait);
    }

    private static bool HasPin(UserSettings s) =>
        !string.IsNullOrWhiteSpace(s.PinHashBase64) && !string.IsNullOrWhiteSpace(s.PinSaltBase64);

    private static byte[] HashPin(string pin, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, KeySizeBytes);
}
