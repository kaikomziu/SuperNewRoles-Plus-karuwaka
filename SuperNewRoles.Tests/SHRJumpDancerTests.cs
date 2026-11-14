using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRJumpDancerTests
{
    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.1f, 0f)]
    [InlineData(0.2f, 0.2f)]
    [InlineData(0.3f, 0.4f)]
    [InlineData(0.4f, 0.2f)]
    [InlineData(0.5f, 0f)]
    [InlineData(0.6f, 0.1f)]
    [InlineData(0.7f, 0.2f)]
    [InlineData(0.8f, 0.1f)]
    [InlineData(0.9f, 0f)]
    [InlineData(5f, 0f)]
    public void NativeTrajectoryMatchesTheTwoOriginalHopsAndReturnsToOrigin(float elapsed, float height)
        => Assert.Equal(height, SHRJumpDancerAbility.Height(elapsed), 5);

    [Theory]
    [InlineData(false, false, false, false, true)]
    [InlineData(false, true, false, false, false)]
    [InlineData(true, true, false, false, true)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, true, true, false, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(false, false, false, true, false)]
    public void GhostOptionDoesNotPermitDisconnectedOrAlreadyJumpingPlayers(bool ghosts, bool dead, bool disconnected, bool jumping, bool expected)
        => Assert.Equal(expected, SHRJumpDancerAbility.CanAffect(ghosts, dead, disconnected, jumping));

    [Fact]
    public void EngineerControlsUseExistingVentRecovery()
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.JumpDancer));
        Assert.Equal(RoleTypes.Engineer, SHRRoleTypes.GetInitialRole(RoleId.JumpDancer));
        Assert.True(SHRVentRecovery.UsesOwnerReplay(RoleId.JumpDancer));
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.JumpDancer, false, VentilationSystem.Operation.Enter));
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.JumpDancer, false, VentilationSystem.Operation.Move));
        Assert.False(SHRSamuraiRestrictions.RejectVent(RoleId.JumpDancer, false, VentilationSystem.Operation.Exit));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(false, true, true)]
    public void GhostJumpTransportRequiresExplicitOptIn(bool alive, bool allowDead, bool expected)
        => Assert.Equal(expected, SHRVanillaRpcRouter.CanTeleportLifeState(alive, allowDead));
}
