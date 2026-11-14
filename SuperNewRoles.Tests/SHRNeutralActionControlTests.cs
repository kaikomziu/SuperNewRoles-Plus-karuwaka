using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNeutralActionControlTests
{
    [Theory]
    [InlineData(RoleId.PartTimer)]
    [InlineData(RoleId.Cupid)]
    [InlineData(RoleId.Truelover)]
    [InlineData(RoleId.PavlovsOwner)]
    public void UnavailableCreationOrEmploymentActionsRemoveTheNativeAbilityWithoutAddingKillControls(RoleId role)
    {
        Assert.Equal(RoleTypes.Phantom, SHRNeutralActionAbility.ControlRoleFor(role, true));
        Assert.Equal(RoleTypes.Crewmate, SHRNeutralActionAbility.ControlRoleFor(role, false));
        Assert.Equal(RoleTypes.Phantom, SHRNeutralActionAbility.ControlRoleFor(role, true));
    }

    [Theory]
    [InlineData(RoleId.Arsonist)]
    [InlineData(RoleId.FalseCharges)]
    public void TargetOrCooldownUnavailabilityDoesNotRemoveReusableNativeActions(RoleId role)
    {
        Assert.Equal(RoleTypes.Phantom, SHRNeutralActionAbility.ControlRoleFor(role, true));
        Assert.Equal(RoleTypes.Phantom, SHRNeutralActionAbility.ControlRoleFor(role, false));
    }
}
