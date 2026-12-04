using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNeutralActionControlTests
{
    [Theory]
    [InlineData(RoleId.PartTimer)]
    [InlineData(RoleId.FalseCharges)]
    [InlineData(RoleId.Cupid)]
    [InlineData(RoleId.Truelover)]
    [InlineData(RoleId.PavlovsOwner)]
    [InlineData(RoleId.Arsonist)]
    public void NativeKillInputsAreHandledAsAbilitiesInsteadOfMurder(RoleId role)
        => Assert.True(SHRNeutralActionAbility.UsesKillInput(role));
    [Theory]
    [InlineData(RoleId.PartTimer, RoleTypes.Impostor)]
    [InlineData(RoleId.Cupid, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.Truelover, RoleTypes.Shapeshifter)]
    [InlineData(RoleId.PavlovsOwner, RoleTypes.Impostor)]
    public void CompletedActionsRemoveKillControlsAndAvailableActionsRestoreThem(RoleId role, RoleTypes controls)
    {
        Assert.Equal(controls, SHRNeutralActionAbility.ControlRoleFor(role, true));
        Assert.Equal(RoleTypes.Crewmate, SHRNeutralActionAbility.ControlRoleFor(role, false));
        Assert.Equal(controls, SHRNeutralActionAbility.ControlRoleFor(role, true));
    }

    [Theory]
    [InlineData(RoleId.Arsonist, RoleTypes.Phantom)]
    [InlineData(RoleId.FalseCharges, RoleTypes.Impostor)]
    public void TargetOrCooldownUnavailabilityDoesNotRemoveReusableNativeActions(RoleId role, RoleTypes controls)
    {
        Assert.Equal(controls, SHRNeutralActionAbility.ControlRoleFor(role, true));
        Assert.Equal(controls, SHRNeutralActionAbility.ControlRoleFor(role, false));
    }
}
