using System;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPsychometristTests
{
    [Theory]
    [InlineData(10.9, 0, 10)]
    [InlineData(10.9, 3, 13)]
    [InlineData(10.9, -3, 7)]
    [InlineData(1, -3, 0)]
    [InlineData(-1, 0, 0)]
    [InlineData(10, 0, 10)]
    public void DeathAgeRetainsOriginalRoundingDeviationAndZeroClamp(double age, int deviation, int expected)
    {
        var death = new DateTime(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, SHRPsychometristAbility.SecondsAgo(death.AddSeconds(age), death, deviation));
    }

    [Theory]
    [InlineData(0f, false, true)]
    [InlineData(0.49f, false, true)]
    [InlineData(0.5f, false, true)]
    [InlineData(0.51f, false, false)]
    [InlineData(0f, true, false)]
    [InlineData(0.5f, true, false)]
    public void ReadRangePreservesHalfUnitLimitAndRejectsReportedBodies(float distance, bool reported, bool expected)
        => Assert.Equal(expected, SHRPsychometristAbility.WithinReadRange(distance, reported));

    [Fact]
    public void InterruptedReadingCanRetryWithoutPayingCooldownAndCompletedReadingPaysOnce()
    {
        var timer = new SHRCrewActionTimer();
        timer.Reset(0f, 0f);
        Assert.True(timer.Queue(0f, 5f));
        Assert.False(timer.Consume(4f, 20f));
        timer.Reset(4f, 0f);
        Assert.True(timer.Queue(4f, 5f));
        Assert.True(timer.Consume(9f, 20f));
        Assert.False(timer.Consume(9f, 20f));
        Assert.False(timer.Queue(28f, 5f));
        Assert.True(timer.Queue(29f, 5f));
    }
}
