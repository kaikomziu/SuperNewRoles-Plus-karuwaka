using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNeutralRoleTests
{
    [Theory]
    [InlineData(RoleId.Opportunist)]
    [InlineData(RoleId.God)]
    [InlineData(RoleId.Workperson)]
    [InlineData(RoleId.Tuna)]
    [InlineData(RoleId.Teruteru)]
    [InlineData(RoleId.Amnesiac)]
    [InlineData(RoleId.FalseCharges)]
    [InlineData(RoleId.PartTimer)]
    [InlineData(RoleId.Sauner)]
    [InlineData(RoleId.Cupid)]
    [InlineData(RoleId.Truelover)]
    [InlineData(RoleId.Arsonist)]
    [InlineData(RoleId.Hitman)]
    [InlineData(RoleId.LoversBreaker)]
    [InlineData(RoleId.Spelunker)]
    [InlineData(RoleId.Jackal)]
    [InlineData(RoleId.Sidekick)]
    [InlineData(RoleId.JackalFriends)]
    [InlineData(RoleId.PavlovsOwner)]
    [InlineData(RoleId.PavlovsDog)]
    [InlineData(RoleId.BlackHatHacker)]
    [InlineData(RoleId.Moira)]
    [InlineData(RoleId.SchrodingersCat)]
    [InlineData(RoleId.OrientalShaman)]
    [InlineData(RoleId.ShermansServant)]
    [InlineData(RoleId.TheThreeLittlePigs)]
    [InlineData(RoleId.TheFirstLittlePig)]
    [InlineData(RoleId.TheSecondLittlePig)]
    [InlineData(RoleId.TheThirdLittlePig)]
    [InlineData(RoleId.Safecracker)]
    [InlineData(RoleId.Vulture)]
    [InlineData(RoleId.WaveCannonJackal)]
    [InlineData(RoleId.SidekickWaveCannon)]
    [InlineData(RoleId.Bullet)]
    public void PassiveNeutralRolesAreAvailableInSHR(RoleId role) => Assert.True(SHRRoleTypes.HasImplementedSupport(role));

    [Theory]
    [InlineData(RoleId.Workperson, true, RoleTypes.Engineer)]
    [InlineData(RoleId.Workperson, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.Tuna, true, RoleTypes.Engineer)]
    [InlineData(RoleId.Teruteru, true, RoleTypes.Engineer)]
    [InlineData(RoleId.God, true, RoleTypes.Crewmate)]
    [InlineData(RoleId.Opportunist, true, RoleTypes.Crewmate)]
    [InlineData(RoleId.Amnesiac, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.FalseCharges, false, RoleTypes.Impostor)]
    [InlineData(RoleId.PartTimer, false, RoleTypes.Impostor)]
    [InlineData(RoleId.Sauner, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.Cupid, false, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.Truelover, false, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.Arsonist, true, RoleTypes.Phantom)]
    [InlineData(RoleId.Hitman, true, RoleTypes.Impostor)]
    [InlineData(RoleId.LoversBreaker, false, RoleTypes.Impostor)]
    [InlineData(RoleId.Spelunker, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.Sidekick, true, RoleTypes.Engineer)]
    [InlineData(RoleId.Sidekick, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.JackalFriends, true, RoleTypes.Engineer)]
    [InlineData(RoleId.JackalFriends, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.PavlovsOwner, false, RoleTypes.Impostor)]
    [InlineData(RoleId.PavlovsDog, true, RoleTypes.Impostor)]
    [InlineData(RoleId.BlackHatHacker, false, RoleTypes.Phantom)]
    [InlineData(RoleId.Moira, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.SchrodingersCat, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.OrientalShaman, true, RoleTypes.Impostor)]
    [InlineData(RoleId.OrientalShaman, false, RoleTypes.Impostor)]
    [InlineData(RoleId.ShermansServant, false, RoleTypes.Phantom)]
    [InlineData(RoleId.TheFirstLittlePig, true, RoleTypes.Crewmate)]
    [InlineData(RoleId.TheSecondLittlePig, true, RoleTypes.Crewmate)]
    [InlineData(RoleId.TheThirdLittlePig, true, RoleTypes.Crewmate)]
    [InlineData(RoleId.Vulture, true, RoleTypes.Engineer)]
    [InlineData(RoleId.Vulture, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.WaveCannonJackal, true, RoleTypes.Phantom)]
    [InlineData(RoleId.SidekickWaveCannon, true, RoleTypes.Engineer)]
    [InlineData(RoleId.SidekickWaveCannon, false, RoleTypes.Crewmate)]
    [InlineData(RoleId.Bullet, true, RoleTypes.Engineer)]
    [InlineData(RoleId.Bullet, false, RoleTypes.Crewmate)]
    public void VentOptionsGrantEngineerControlsWithoutImpostorPrivileges(RoleId role, bool vent, RoleTypes expected)
        => Assert.Equal(expected, SHRNeutralRoleAbility.NativeRole(role, vent));

    [Theory]
    [InlineData(RoleId.PartTimer, RoleTypes.Impostor)]
    [InlineData(RoleId.FalseCharges, RoleTypes.Impostor)]
    [InlineData(RoleId.Cupid, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.Truelover, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.Arsonist, RoleTypes.Phantom)]
    [InlineData(RoleId.BlackHatHacker, RoleTypes.Phantom)]
    [InlineData(RoleId.WaveCannonJackal, RoleTypes.Phantom)]
    public void NeutralControlViewsHideRealImpostorsAndTheControlDisguise(RoleId role, RoleTypes self)
    {
        Assert.Equal(RoleTypes.Scientist, SHRRoleAssignment.GetViewRole(RoleId.Impostor, RoleTypes.Impostor, false, true, role, true, true));
        Assert.Equal(RoleTypes.Scientist, SHRRoleAssignment.GetViewRole(role, RoleTypes.Crewmate, false, true, RoleId.Crewmate, true, false));
        Assert.Equal(self, SHRRoleAssignment.GetViewRole(role, RoleTypes.Crewmate, true, true, role, true, false));
    }

    [Theory]
    [InlineData(-1f, 10f, 0)]
    [InlineData(0f, 10f, 0)]
    [InlineData(2.5f, 10f, 25)]
    [InlineData(10f, 10f, 100)]
    [InlineData(90f, 10f, 100)]
    [InlineData(1f, 0f, 0)]
    [InlineData(float.NaN, 10f, 0)]
    public void InfectionPercentStaysWithinDisplayBounds(float timer, float duration, int expected)
        => Assert.Equal(expected, SHRBlackHatHackerAbility.InfectionPercent(timer, duration));

    [Theory]
    [InlineData(0, 12.5f, 2.2f, true)]
    [InlineData(0, 22.5f, 2.55f, false)]
    [InlineData(1, 22.5f, 2.55f, true)]
    [InlineData(1, 12.5f, 2.2f, false)]
    [InlineData(2, -13.7f, -15f, true)]
    [InlineData(2, 8f, -14.6f, true)]
    [InlineData(2, 8f, -13f, false)]
    public void SaunaProgressRequiresTheCurrentStageRoom(int stage, float x, float y, bool expected)
        => Assert.Equal(expected, SuperNewRoles.Roles.Neutral.SaunerAbility.CheckRoom(
            (SuperNewRoles.Roles.Neutral.Sauner.SaunerState)stage, x, y));

    [Theory]
    [InlineData(SystemTypes.Electrical, (byte)2, TaskTypes.FixLights)]
    [InlineData(SystemTypes.Comms, (byte)16, TaskTypes.FixComms)]
    [InlineData(SystemTypes.LifeSupp, (byte)64, TaskTypes.RestoreOxy)]
    [InlineData(SystemTypes.Reactor, (byte)64, TaskTypes.ResetReactor)]
    [InlineData(SystemTypes.Laboratory, (byte)64, TaskTypes.ResetReactor)]
    [InlineData(SystemTypes.HeliSabotage, (byte)16, TaskTypes.ResetReactor)]
    public void HostRepairRestrictionsCheckTheRequestedSabotageType(SystemTypes system, byte amount, TaskTypes task)
    {
        Assert.True(SHRNeutralRoleAbility.RejectRepair(system, amount, requested => requested != task));
        Assert.False(SHRNeutralRoleAbility.RejectRepair(system, amount, _ => true));
    }

    [Theory]
    [InlineData(SystemTypes.Electrical, (byte)128)]
    [InlineData(SystemTypes.Comms, (byte)128)]
    [InlineData(SystemTypes.Reactor, (byte)128)]
    [InlineData(SystemTypes.Sabotage, (byte)3)]
    public void RepairRestrictionsDoNotConfuseSabotageStartWithRepair(SystemTypes system, byte amount)
        => Assert.False(SHRNeutralRoleAbility.RejectRepair(system, amount, _ => false));

    [Theory]
    [InlineData(RoleId.Workperson)]
    [InlineData(RoleId.Tuna)]
    [InlineData(RoleId.Teruteru)]
    [InlineData(RoleId.God)]
    public void NeutralControlRolesNeverGrantSabotageAndRejectDisabledVenting(RoleId role)
    {
        Assert.True(SHRSamuraiRestrictions.RejectSabotage(role, true));
        Assert.True(SHRSamuraiRestrictions.RejectVent(role, false, VentilationSystem.Operation.Enter));
        Assert.False(SHRSamuraiRestrictions.RejectVent(role, false, VentilationSystem.Operation.Exit));
    }
}
