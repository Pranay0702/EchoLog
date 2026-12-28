using System.Security.Cryptography;
using System.Text;
using Journal.Data;
using Journal.Models;
using Journal.Services;

namespace Journal.Tests;

public class EncryptionTests : TestJournal
{
    private const string Secret = "Zebra crossing at midnight";
    private SecurityService Security => new(Db, Clock);

    private async Task WriteSecretAsync()
    {
        var entry = Entry(Today, Secret, "Nostalgic", "Hideaway");
        entry.Title = "Lighthouse";
        await Db.SaveEntryAsync(entry);
        await Db.AddPhotoAsync(Today, Encoding.ASCII.GetBytes("PhotoBytes"));
    }

    private void AssertUnreadable()
    {
        var file = FileText();
        foreach (var word in new[] { Secret, "Lighthouse", "Nostalgic", "Hideaway", "PhotoBytes" })
            Assert.DoesNotContain(word, file);
    }

    [Fact]
    public async Task A_pin_makes_the_file_unreadable()
    {
        await WriteSecretAsync();
        Assert.Contains(Secret, FileText());
        await Security.SetPinAsync("2468");
        AssertUnreadable();
        Assert.Equal(Secret, (await Db.GetEntryByDateAsync(Today))!.Content);
    }

    [Fact]
    public async Task What_is_written_later_is_unreadable_too()
    {
        await Security.SetPinAsync("2468");
        await WriteSecretAsync();
        await Db.SetFavoriteAsync((await Db.GetEntryByDateAsync(Today))!, true);
        AssertUnreadable();
        Assert.True((await Db.GetEntryByDateAsync(Today))!.IsFavorite);
    }

    [Fact]
    public async Task After_a_restart_entries_need_the_pin()
    {
        await WriteSecretAsync();
        await Security.SetPinAsync("2468");

        var reopened = Reopen();
        await Assert.ThrowsAsync<InvalidOperationException>(reopened.GetEntriesAsync);
        await Assert.ThrowsAsync<InvalidOperationException>(() => reopened.SaveEntryAsync(Entry(Today)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => reopened.ImportAsync([(Entry(Today.AddDays(-1)), [])]));
        Assert.True(await reopened.HasEntryAsync(Today)); // Reminders need this while locked.

        var security = new SecurityService(reopened, Clock);
        Assert.False((await security.VerifyPinAsync("2469")).Ok);
        Assert.Null(reopened.Key);
        Assert.True((await security.VerifyPinAsync("2468")).Ok);
        Assert.Equal(Secret, Assert.Single(await reopened.GetEntriesAsync()).Content);
        Assert.Equal("PhotoBytes", Encoding.ASCII.GetString(Assert.Single(await reopened.GetPhotosAsync(Today)).Data));
    }

    [Fact]
    public async Task Changing_the_pin_keeps_the_recovery_code()
    {
        await WriteSecretAsync();
        var code = await Security.SetPinAsync("2468");
        Assert.Null(await Security.SetPinAsync("a new password"));

        var reopened = Reopen();
        var security = new SecurityService(reopened, Clock);
        Assert.False((await security.VerifyPinAsync("2468")).Ok);
        Assert.False(await security.RecoverAsync("AAAA-AAAA-AAAA-AAAA-AAAA"));
        Assert.True(await security.RecoverAsync(code!.ToLowerInvariant().Replace('-', ' ')));
        Assert.Equal(Secret, Assert.Single(await reopened.GetEntriesAsync()).Content);
        Assert.False((await reopened.GetSettingsAsync()).HasPin);
    }

    [Fact]
    public async Task A_new_recovery_code_replaces_the_old_one()
    {
        var old = await Security.SetPinAsync("2468");
        var code = await Security.NewRecoveryCodeAsync();
        Assert.False(await Security.RecoverAsync(old!));
        Assert.True(await Security.RecoverAsync(code));
    }

    [Fact]
    public async Task Removing_the_pin_decrypts_the_journal()
    {
        await WriteSecretAsync();
        await Security.SetPinAsync("2468");
        await Security.ClearPinAsync();
        Assert.Equal(Secret, Assert.Single(await Reopen().GetEntriesAsync()).Content);
        Assert.Single(await Reopen().GetPhotosAsync(Today));
    }

    [Fact]
    public async Task Pins_from_before_encryption_still_work()
    {
        await WriteSecretAsync();
        var salt = JournalCipher.NewSalt();
        await Db.UpdateSettingsAsync(s =>
        {
            (s.PinSaltBase64, s.PinIterations, s.LockEnabled) = (Convert.ToBase64String(salt), 120_000, true);
            s.PinHashBase64 = Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2("2468", salt, 120_000, HashAlgorithmName.SHA256, 32));
        });
        Assert.False((await Security.VerifyPinAsync("2469")).Ok);
        Assert.True((await Security.VerifyPinAsync("2468")).Ok);
        AssertUnreadable();

        var state = new AppState();
        state.Apply(await Db.GetSettingsAsync());
        Assert.False(state.HasRecoveryCode); // Settings offers to make one.
        Assert.True((await new SecurityService(Reopen(), Clock).VerifyPinAsync("2468")).Ok);
    }

    [Fact]
    public void Entries_cant_be_moved_to_another_day()
    {
        var key = JournalCipher.NewKey();
        var value = JournalCipher.Seal(key, [1, 2, 3], "2026-06-15");
        Assert.Equal(new byte[] { 1, 2, 3 }, JournalCipher.Open(key, value, "2026-06-15"));
        Assert.Null(JournalCipher.TryOpen(key, value, "2026-06-16"));
        value[^1] ^= 1;
        Assert.Null(JournalCipher.TryOpen(key, value, "2026-06-15"));
    }

    [Fact]
    public async Task A_backup_can_have_a_password()
    {
        await WriteSecretAsync();
        using var file = new MemoryStream();
        await new BackupService(Db).WriteAsync(file, "backup password");
        Assert.DoesNotContain(Secret, Encoding.UTF8.GetString(file.ToArray()));

        var other = NewDatabase();
        async Task<BackupService.RestoreResult> Restore(string? password)
        {
            file.Position = 0;
            return await new BackupService(other).RestoreAsync(file, password);
        }
        await Assert.ThrowsAsync<BackupPasswordException>(() => Restore(null));
        await Assert.ThrowsAsync<BackupPasswordException>(() => Restore("wrong"));
        Assert.Equal(new(1, 0, 0), await Restore("backup password"));
        Assert.Equal(Secret, Assert.Single(await other.GetEntriesAsync()).Content);
        Assert.Single(await other.GetPhotosAsync(Today));
    }
}
