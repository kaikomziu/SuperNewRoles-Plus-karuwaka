using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRMadmateActionsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RaccoonCannotStartSabotageEvenWhenItsNativeShapeshifterRoleAllowsIt(bool nativePermission)
    {
        Assert.True(SHRSamuraiRestrictions.RejectSabotage(RoleId.MadRaccoon, nativePermission));
        Assert.False(SHRSamuraiRestrictions.RejectSabotage(RoleId.Impostor, nativePermission));
    }

    [Theory]
    [InlineData(RoleId.Worshiper)]
    public void PetActionsKeepTheConfiguredRealVentInsteadOfUsingItAsAnAbility(RoleId role)
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(role));
        Assert.True(SHRCrewActionAbility.Supports(role));
        Assert.Equal(SHRAbilityTrigger.Pet, SHRCrewActionAbility.TriggerFor(role));
        Assert.False(SHRCrewActionAbility.UsesEngineer(role));
        Assert.Equal(RoleTypes.Crewmate, SHRHackerMadmateAbility.ControlRoleFor(role, false));
        Assert.Equal(RoleTypes.Engineer, SHRHackerMadmateAbility.ControlRoleFor(role, true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RaccoonRetainsShapeSelectionWithoutSeeingImpostorsBeforeUnlock(bool vent)
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.MadRaccoon));
        Assert.Equal(RoleTypes.Shapeshifter, SHRHackerMadmateAbility.ControlRoleFor(RoleId.MadRaccoon, vent));
        Assert.Equal(RoleTypes.Scientist, SHRRoleAssignment.GetViewRole(RoleId.Impostor, RoleTypes.Impostor,
            false, true, RoleId.MadRaccoon, true, true));
        Assert.Equal(RoleTypes.Crewmate, SHRRoleAssignment.GetViewRole(RoleId.MadRaccoon, RoleTypes.Crewmate,
            false, true, RoleId.Crewmate, true, false));
    }

    [Theory]
    [InlineData(AssignedTeamType.Crewmate, RoleTypes.Crewmate)]
    [InlineData(AssignedTeamType.Neutral, RoleTypes.Crewmate)]
    [InlineData(AssignedTeamType.Impostor, RoleTypes.Impostor)]
    public void GiftsPreserveTheNewRolesRealFactionOnTheHost(AssignedTeamType team, RoleTypes expected)
        => Assert.Equal(expected, SantaAbility.CanonicalRole(team));

    [Fact]
    public void BlackSantaCannotGiveUnsupportedRolesEvenWhenTheyHaveAllTheWeight()
    {
        var tickets = SantaAbility.BuildTickets(new[] { (RoleId.Crab, 100), (RoleId.SelfBomber, 5) }, true);
        Assert.Equal(new[] { RoleId.SelfBomber }, tickets);
        Assert.True(SantaAbility.IsUnavailableSHROption("BlackSantaCrabPercentage"));
        Assert.True(SantaAbility.IsUnavailableSHROption("BlackSantaMushroomerPercentage"));
        Assert.True(SantaAbility.IsUnavailableSHROption("BlackSantaNecromancerPercentage"));
    }
}
