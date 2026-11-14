using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPrivateSnapTests
{
    [Theory]
    [InlineData(10f, -8f, 0.2f, 0.3f, 0f, -0.36f)]
    [InlineData(-12f, 5f, 0f, 0f, 0.1f, 0.4f)]
    public void LandingPlacesColliderAtVentDestination(float x, float y, float vx, float vy, float cx, float cy)
    {
        var landing = SHRPrivatePlayerEffects.VentLanding(x, y, vx, vy, cx, cy);
        Assert.Equal(x + vx, landing.X + cx, 4);
        Assert.Equal(y + vy, landing.Y + cy, 4);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65520)]
    public void RepeatedStationaryActivationsRemainNewerThanExitSnapshots(int sequence)
    {
        var clock = new SHRPrivateSnapClock();
        ushort actual = (ushort)sequence;
        ushort previous = actual;
        for (int i = 0; i < 10; i++)
        {
            ushort enter = clock.Next(actual, false);
            Assert.True(unchecked((short)(enter - previous)) > 0);
            ushort restore = clock.Next(actual, true);
            Assert.True(unchecked((short)(restore - enter)) > 0);
            clock.ReserveExit();
            previous = unchecked((ushort)(restore + 128));
            ushort authoritative = unchecked((ushort)(actual + clock.RestoreAdvance(actual)));
            Assert.True(unchecked((short)(authoritative - previous)) > 0);
        }
    }

    [Fact]
    public void OwnerMovementAdvancingPastPrivateSnapshotIsRespected()
    {
        var clock = new SHRPrivateSnapClock();
        clock.Next(100, false);
        Assert.Equal((ushort)1012, clock.Next(500, false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EntryRemainsAheadOfMovementWhileVentAnimationCompletes(bool wrap)
    {
        ushort actual = wrap ? (ushort)65520 : (ushort)100;
        var clock = new SHRPrivateSnapClock();
        ushort entry = clock.Next(actual, false);
        for (int movement = 1; movement <= 128; movement++)
            Assert.True(unchecked((short)(entry - (ushort)(actual + movement))) > 0);
        ushort exit = clock.Next(unchecked((ushort)(actual + 128)), true);
        Assert.True(unchecked((short)(exit - entry)) > 0);
    }

    [Fact]
    public void VisibilityTransitionsUseNormalVentEntryAndExit()
    {
        Assert.Equal(RpcCalls.EnterVent, SHRPrivatePlayerEffects.VentTransition(true));
        Assert.Equal(RpcCalls.ExitVent, SHRPrivatePlayerEffects.VentTransition(false));
    }
}
