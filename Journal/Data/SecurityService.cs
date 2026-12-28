using System.Security.Cryptography;
using System.Text;
using Journal.Models;

namespace Journal.Data;

/// <summary>
/// Setting a PIN encrypts the journal with a random key. That key is stored twice, encrypted:
/// once with the PIN and once with a recovery code. Neither the PIN nor the code is stored.
/// Repeated wrong guesses have to wait longer each time.
/// </summary>
public sealed class SecurityService(AppDatabase db, TimeProvider? time = null)
{
    private const int FreeAttempts = 5;
    private const string PinPurpose = "pin", RecoveryPurpose = "recovery";
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTVWXYZ23456789"; // Without look-alikes such as O and 0.
    private const int CodeLength = 20;
    private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(15);

    public const int MinPinLength = 4;
    public const int MinPasswordLength = 8;
    public const int MaxLength = 64;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Whether the PIN was right, and how long to wait before the next guess.</summary>
    public readonly record struct PinCheck(bool Ok, TimeSpan Wait)
    {
        public string? Error => Ok ? null
            : Wait <= TimeSpan.Zero ? "That PIN isn't right."
            : Wait.TotalSeconds <= 90 ? $"Too many wrong PINs. Try again in {Math.Ceiling(Wait.TotalSeconds):N0} seconds."
            : $"Too many wrong PINs. Try again in {Math.Ceiling(Wait.TotalMinutes):N0} minutes.";
    }

    /// <summary>What's wrong with a new PIN or password, or null when it's fine.</summary>
    public static string? Problem(string pin) =>
        pin.Length > MaxLength ? $"Use up to {MaxLength} characters."
        : pin.Length < (pin.All(char.IsAsciiDigit) ? MinPinLength : MinPasswordLength)
            ? $"Use at least {MinPinLength} digits, or a password of at least {MinPasswordLength} characters."
        : pin.Distinct().Count() == 1 || pin.Zip(pin.Skip(1), (a, b) => b - a).Distinct().ToList() is [1 or -1]
            ? "That's too easy to guess. Avoid repeats like 1111 and runs like 1234."
        : null;

    /// <summary>
    /// Sets or changes the PIN, encrypting the journal the first time.
    /// Returns a recovery code when there wasn't one yet. It can't be shown again.
    /// </summary>
    public async Task<string?> SetPinAsync(string pin)
    {
        if (Problem(pin) is { } problem)
            throw new ArgumentException(problem);

        var code = (await db.GetSettingsAsync()).RecoveryKeyBase64 is null ? NewCode() : null;
        await StorePinAsync(pin, code);
        return code;
    }

    /// <summary>Replaces the recovery code. The journal has to be unlocked.</summary>
    public async Task<string> NewRecoveryCodeAsync()
    {
        var key = db.Key ?? throw new InvalidOperationException("Set a PIN first.");
        var code = NewCode();
        await db.UpdateSettingsAsync(s => s.RecoveryKeyBase64 = SealWithCode(key, code));
        return code;
    }

    /// <summary>Removes the PIN and the encryption.</summary>
    public Task ClearPinAsync() => db.ChangeKeyAsync(null, s =>
    {
        s.PinSaltBase64 = s.PinHashBase64 = s.PinKeyBase64 = s.RecoveryKeyBase64 = null;
        (s.LockEnabled, s.PinHasLetters) = (false, false);
        (s.FailedPinAttempts, s.PinBlockedUntil) = (0, null);
    });

    /// <summary>Opens the journal with the recovery code and removes the forgotten PIN. Returns false for a wrong code.</summary>
    public async Task<bool> RecoverAsync(string code)
    {
        var settings = await db.GetSettingsAsync();
        if (settings.RecoveryKeyBase64 is null
            || JournalCipher.TryOpen(CodeKey(code), Convert.FromBase64String(settings.RecoveryKeyBase64), RecoveryPurpose) is not { } key)
            return false;

        db.Unlock(key);
        await ClearPinAsync();
        return true;
    }

    /// <summary>Checks the PIN and, when it's right, makes the entries readable.</summary>
    public async Task<PinCheck> VerifyPinAsync(string pin)
    {
        var settings = await db.GetSettingsAsync();
        if (!settings.HasPin)
            return new(true, default);

        var now = _time.GetUtcNow().UtcDateTime;
        if (settings.PinBlockedUntil is { } until && until > now)
            // Never longer than the maximum, in case the clock was moved back.
            return new(false, until - now < MaxWait ? until - now : MaxWait);

        var pinKey = await JournalCipher.DeriveKeyAsync(pin, Convert.FromBase64String(settings.PinSaltBase64!), settings.PinIterations);
        bool ok;
        if (settings.PinKeyBase64 is not null)
        {
            var key = JournalCipher.TryOpen(pinKey, Convert.FromBase64String(settings.PinKeyBase64), PinPurpose);
            ok = key is not null;
            if (ok)
                db.Unlock(key!);
        }
        else
        {
            // A PIN from before encryption. The first right PIN encrypts the journal.
            ok = CryptographicOperations.FixedTimeEquals(pinKey, Convert.FromBase64String(settings.PinHashBase64!));
            if (ok)
                await StorePinAsync(pin, code: null);
        }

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

    private async Task StorePinAsync(string pin, string? code)
    {
        var key = db.Key ?? JournalCipher.NewKey();
        var salt = JournalCipher.NewSalt();
        var pinKey = await JournalCipher.DeriveKeyAsync(pin, salt, JournalCipher.Iterations);

        void Change(UserSettings s)
        {
            s.PinSaltBase64 = Convert.ToBase64String(salt);
            s.PinIterations = JournalCipher.Iterations;
            s.PinKeyBase64 = Convert.ToBase64String(JournalCipher.Seal(pinKey, key, PinPurpose));
            s.PinHashBase64 = null;
            s.PinHasLetters = !pin.All(char.IsAsciiDigit);
            s.LockEnabled = true;
            if (code is not null)
                s.RecoveryKeyBase64 = SealWithCode(key, code);
        }

        if (db.Key is null)
            await db.ChangeKeyAsync(key, Change);
        else
            await db.UpdateSettingsAsync(Change);
    }

    private static string NewCode() =>
        string.Join('-', RandomNumberGenerator.GetString(CodeAlphabet, CodeLength).Chunk(4).Select(c => new string(c)));

    private static string SealWithCode(byte[] key, string code) =>
        Convert.ToBase64String(JournalCipher.Seal(CodeKey(code), key, RecoveryPurpose));

    // The code is long and random, so unlike a PIN it doesn't need slow hashing.
    private static byte[] CodeKey(string code) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(new string(code.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray())));
}
