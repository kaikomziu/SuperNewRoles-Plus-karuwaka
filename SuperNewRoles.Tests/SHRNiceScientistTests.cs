using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNiceScientistTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NiceScientistIsHiddenFromLivingCrewAndImpostors(bool impostor, bool expected)
        => Assert.Equal(expected, SHRPrivatePlayerEffects.ScientistShouldHide(false, true, impostor, false, false, false, false));

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, true)]
    public void SelfGhostAndEnabledLighterCanStillSeeNiceScientist(bool self, bool dead, bool lighterCanSee, bool lighterActive)
        => Assert.False(SHRPrivatePlayerEffects.ScientistShouldHide(self, true, true, dead, lighterCanSee, lighterActive, false));

    [Fact]
    public void PhantomControlsDoNotGrantCrewAnEnemyTeamView()
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.NiceScientist));
        Assert.Equal(RoleTypes.Phantom, SHRRoleTypes.GetInitialRole(RoleId.NiceScientist));
        Assert.Equal(SHRAbilityTrigger.Phantom, SHRCrewBoostAbility.TriggerFor(RoleId.NiceScientist));
        Assert.False(SHRCrewBoostAbility.UsesEngineer(RoleId.NiceScientist));
        Assert.Equal(RoleTypes.Scientist, SHRRoleAssignment.GetViewRole(RoleId.Impostor, RoleTypes.Impostor, false, true, RoleId.NiceScientist, true, true));
        Assert.True(SHRSamuraiRestrictions.RejectSabotage(RoleId.NiceScientist, true));
    }
}
