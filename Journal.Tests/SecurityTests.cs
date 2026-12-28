using Journal.Data;
using Journal.Services;

namespace Journal.Tests;

public class SecurityTests : TestJournal
{
    private SecurityService Security => new(Db, Clock);

    [Theory]
    [InlineData("2468", true)]
    [InlineData("80519273", true)]
    [InlineData("123", false)]
    [InlineData("123456789", false)]
    [InlineData("a longer password", true)]
    [InlineData("short", false)]
    [InlineData("aaaaaaaa", false)]
    [InlineData("12a4", false)]
    [InlineData("1111", false)]
    [InlineData("1234", false)]
    [InlineData("9876", false)]
    public void Weak_pins_are_refused(string pin, bool ok) => Assert.Equal(ok, SecurityService.Problem(pin) is null);

    [Fact]
    public async Task The_right_pin_works_and_isnt_stored_as_text()
    {
        await Security.SetPinAsync("2468");
        Assert.True((await Security.VerifyPinAsync("2468")).Ok);
        Assert.False((await Security.VerifyPinAsync("2469")).Ok);
        Assert.DoesNotContain("2468", FileText());
    }

    [Fact]
    public async Task Repeated_wrong_pins_have_to_wait()
    {
        await Security.SetPinAsync("2468");
        for (var i = 0; i < 4; i++)
            Assert.Equal(TimeSpan.Zero, (await Security.VerifyPinAsync("0000")).Wait);
        Assert.Equal(30, (await Security.VerifyPinAsync("0000")).Wait.TotalSeconds);

        // A new service, as after restarting the app: even the right PIN waits.
        Assert.False((await Security.VerifyPinAsync("2468")).Ok);
        Clock.Now = Clock.Now.AddSeconds(31);
        Assert.Equal(60, (await Security.VerifyPinAsync("0000")).Wait.TotalSeconds);
        Clock.Now = Clock.Now.AddSeconds(61);
        Assert.True((await Security.VerifyPinAsync("2468")).Ok);
        Assert.Equal(0, (await Db.GetSettingsAsync()).FailedPinAttempts);
    }

    [Fact]
    public async Task The_app_starts_locked_only_with_a_pin()
    {
        var state = new AppState();
        state.Apply(await Db.GetSettingsAsync());
        Assert.True(state.IsUnlocked);

        await Security.SetPinAsync("2468");
        state.Apply(await Db.GetSettingsAsync());
        Assert.True(state.IsUnlocked); // Setting a PIN doesn't lock the open app.
        state.Lock();
        Assert.False(state.IsUnlocked);

        var restarted = new AppState();
        restarted.Apply(await Db.GetSettingsAsync());
        Assert.False(restarted.IsUnlocked);
    }
}
