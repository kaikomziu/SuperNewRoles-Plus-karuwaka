using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRRoleTypeUpdaterTests
{
    [Theory]
    [InlineData(RoleId.PavlovsDog, RoleId.PavlovsDog, true, true, true)]
    [InlineData(RoleId.PavlovsOwner, RoleId.PavlovsOwner, true, true, true)]
    [InlineData(RoleId.PavlovsDog, RoleId.Crewmate, true, true, false)]
    [InlineData(RoleId.PavlovsDog, RoleId.PavlovsDog, false, true, false)]
    [InlineData(RoleId.PavlovsDog, RoleId.PavlovsDog, true, false, false)]
    public void DelayedRoleUpdatesCannotOverwriteANewerRoleOrDeath(RoleId requested, RoleId current, bool alive, bool connected, bool expected)
        => Assert.Equal(expected, SHRRoleTypeUpdater.IsCurrent(requested, current, alive, connected));

    [Fact]
    public void DogHasKillControlsAndOwnerCanReturnToCreationAfterWaiting()
    {
        Assert.Equal(RoleTypes.Impostor, SHRNeutralRoleAbility.NativeRole(RoleId.PavlovsDog, true));
        Assert.Equal(RoleTypes.Impostor, SHRNeutralActionAbility.ControlRoleFor(RoleId.PavlovsOwner, true));
        Assert.Equal(RoleTypes.Crewmate, SHRNeutralActionAbility.ControlRoleFor(RoleId.PavlovsOwner, false));
        Assert.Equal(RoleTypes.Impostor, SHRNeutralActionAbility.ControlRoleFor(RoleId.PavlovsOwner, true));
    }
}
