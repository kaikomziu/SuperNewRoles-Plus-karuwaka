using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRVentTrapperTests
{
    [Fact]
    public void TrapIsOwnerImmuneSingleUseAndCannotBePlacedAgainOnTheSameVent()
    {
        var traps = new SHRVentTrapLedger();
        Assert.True(traps.Place(7));
        Assert.False(traps.Place(7));
        Assert.False(traps.CanTrigger(7, true));
        Assert.True(traps.CanTrigger(7, false));
        Assert.True(traps.Consume(7));
        Assert.False(traps.CanTrigger(7, false));
        Assert.False(traps.Consume(7));
        Assert.False(traps.Place(7));
        Assert.True(traps.Place(8));
    }

    [Fact]
    public void DelayedReleaseCannotClearANewerStun()
    {
        var clock = new SHRVentTrapStunClock();
        clock.Set(1, 10f, 5f, 100);
        Assert.Equal(4f, clock.Remaining(1, 11f));
        clock.Set(1, 12f, 7f, 101);
        Assert.False(clock.Remove(1, 100));
        Assert.Equal(6f, clock.Remaining(1, 13f));
        Assert.Equal(0f, clock.Remaining(1, 20f));
        Assert.True(clock.Remove(1, 101));
        Assert.Equal(-1, clock.Serial(1));
    }

    [Fact]
    public void CancelledPlantCannotFinishOrConsumeAnotherCharge()
    {
        var timer = new SHRCrewActionTimer();
        timer.Reset(0f, 20f);
        Assert.False(timer.Queue(19f, 3f));
        Assert.True(timer.Queue(20f, 3f));
        Assert.False(timer.Consume(22f, 20f));
        timer.Reset(22f, 20f);
        Assert.False(timer.Consume(23f, 20f));
        Assert.True(timer.Queue(42f, 3f));
        Assert.True(timer.Consume(45f, 20f));
        Assert.False(timer.Consume(45f, 20f));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void EngineerRoleKeepsTheRealVentOption(bool canVent, bool rejected)
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.VentTrapper));
        Assert.Equal(RoleTypes.Engineer, SHRRoleTypes.GetInitialRole(RoleId.VentTrapper));
        Assert.Equal(rejected, SHRSamuraiRestrictions.RejectVent(RoleId.VentTrapper, canVent, VentilationSystem.Operation.Enter));
        Assert.Equal(rejected, SHRSamuraiRestrictions.RejectVent(RoleId.VentTrapper, canVent, VentilationSystem.Operation.Move));
        Assert.False(SHRSamuraiRestrictions.RejectVent(RoleId.VentTrapper, canVent, VentilationSystem.Operation.Exit));
        Assert.True(SHRVentRecovery.UsesOwnerReplay(RoleId.VentTrapper));
    }
}
