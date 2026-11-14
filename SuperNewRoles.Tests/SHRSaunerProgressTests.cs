using SuperNewRoles.Roles.Neutral;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRSaunerProgressTests
{
    [Fact]
    public void RepeatedFixedUpdatesWithinOneDisplayedSecondDoNotRequireAnotherSync()
    {
        var first = SaunerAbility.ProgressStamp(Sauner.SaunerState.Darkroom, 179.98f, false);
        var next = SaunerAbility.ProgressStamp(Sauner.SaunerState.Darkroom, 179.5f, false);
        var boundary = SaunerAbility.ProgressStamp(Sauner.SaunerState.Darkroom, 179f, false);
        Assert.Equal(first, next);
        Assert.NotEqual(first, boundary);
    }

    [Fact]
    public void StageAndWinTransitionsSynchronizeEvenWhenDisplayedSecondsMatch()
    {
        var darkroom = SaunerAbility.ProgressStamp(Sauner.SaunerState.Darkroom, 20f, false);
        var shower = SaunerAbility.ProgressStamp(Sauner.SaunerState.Shower, 20f, false);
        var deck = SaunerAbility.ProgressStamp(Sauner.SaunerState.ObservationDeck, 0f, false);
        var won = SaunerAbility.ProgressStamp(Sauner.SaunerState.ObservationDeck, 0f, true);
        Assert.NotEqual(darkroom, shower);
        Assert.NotEqual(deck, won);
    }

    [Theory]
    [InlineData(-0.02f, 0)]
    [InlineData(0f, 0)]
    [InlineData(0.02f, 1)]
    [InlineData(1f, 1)]
    [InlineData(1.02f, 2)]
    public void SynchronizationUsesTheSameCeilingAndZeroClampAsTaskDisplay(float remaining, int expected)
        => Assert.Equal(expected, SaunerAbility.ProgressStamp(Sauner.SaunerState.Shower, remaining, false).Seconds);
}
