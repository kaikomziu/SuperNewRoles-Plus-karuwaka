using System.Collections.Generic;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRWiseManStepTests
{
    [Theory]
    [InlineData(true, true, true, false, false, true)]
    [InlineData(false, true, true, false, false, false)]
    [InlineData(true, false, true, false, false, false)]
    [InlineData(true, true, false, false, false, false)]
    [InlineData(true, true, true, true, false, false)]
    [InlineData(true, true, true, false, true, false)]
    public void StepOnlyRunsDuringTheEnabledLivingTaskPhase(bool active, bool enabled, bool alive, bool meeting, bool blackout, bool expected)
        => Assert.Equal(expected, SHRWiseManStep.ShouldStep(active, enabled, alive, meeting, blackout));

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-12.5f, 9f)]
    public void NativeMovementPacketOnlyMovesRightByOneHundredthOfAWorldUnit(float x, float y)
    {
        var positions = new List<(float X, float Y)>();
        var header = new List<int>();
        SHRWiseManStep.WriteFrames(65535, x, y, sequence => header.Add(sequence), count => header.Add(count),
            (px, py) => positions.Add((px, py)));
        Assert.Equal(new[] { 65535, 1 }, header);
        Assert.Single(positions);
        Assert.Equal(x + 0.01f, positions[0].X);
        Assert.Equal(y, positions[0].Y);
    }
}
