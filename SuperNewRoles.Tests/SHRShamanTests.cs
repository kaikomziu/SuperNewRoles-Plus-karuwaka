using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRShamanTests
{
    [Theory]
    [InlineData(false, true, true, RoleTypes.Impostor)]
    [InlineData(true, true, true, RoleTypes.Engineer)]
    [InlineData(true, true, false, RoleTypes.Crewmate)]
    [InlineData(true, false, true, RoleTypes.Impostor)]
    public void TaskModePreservesTaskAccessWithoutReplacingTheServantCreationButton(bool tasks, bool required, bool vent, RoleTypes expected)
        => Assert.Equal(expected, SHRShamanAbility.RoleFor(tasks, required, vent));
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ServantVentInputIsAnAbilityAndAlwaysUsesTheRecoveryPath(bool canUseVent)
    {
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.ShermansServant, canUseVent, VentilationSystem.Operation.Enter));
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.ShermansServant, canUseVent, VentilationSystem.Operation.Move));
        Assert.False(SHRSamuraiRestrictions.RejectVent(RoleId.ShermansServant, canUseVent, VentilationSystem.Operation.Exit));
        Assert.True(SHRVentRecovery.UsesOwnerReplay(RoleId.ShermansServant));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ShamanRealVentsFollowItsVentOption(bool enabled, bool rejected)
    {
        Assert.Equal(rejected, SHRSamuraiRestrictions.RejectVent(RoleId.OrientalShaman, enabled, VentilationSystem.Operation.Enter));
        Assert.False(SHRVentRecovery.UsesOwnerReplay(RoleId.OrientalShaman));
    }
}
