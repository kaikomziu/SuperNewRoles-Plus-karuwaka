using SuperNewRoles.Roles.Neutral;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRHitmanProgressTests
{
    [Theory]
    [InlineData(true, false, false, false, false, false, true)]
    [InlineData(false, false, false, false, false, false, false)]
    [InlineData(true, true, false, false, false, false, false)]
    [InlineData(true, false, true, false, false, false, false)]
    [InlineData(true, false, false, true, false, false, false)]
    [InlineData(true, false, false, false, true, false, false)]
    [InlineData(true, false, false, false, false, true, false)]
    public void HostAndClientCountdownShareTheSamePauseConditions(bool started, bool gameOver, bool intro, bool meeting, bool waitingSpawn, bool blackout, bool expected)
        => Assert.Equal(expected, HitmanAbility.CanTickSHRClock(started, gameOver, intro, meeting, waitingSpawn, blackout));

    [Fact]
    public void CounterSynchronizationAlsoReplacesTheClientCountdownAfterWrongTargetKill()
    {
        var ability = new HitmanAbility(new HitmanData(30f, 60f, 3, 3, false, true, false, true));
        ability.SetCount(0, 0, 2.5f);
        Assert.Equal(2.5f, ability.TargetTimeRemaining);
        ability.SetCount(0, 1, 60f);
        Assert.Equal(60f, ability.TargetTimeRemaining);
        ability.SetCount(1, 1, 45f);
        Assert.Equal(45f, ability.TargetTimeRemaining);
    }
}
