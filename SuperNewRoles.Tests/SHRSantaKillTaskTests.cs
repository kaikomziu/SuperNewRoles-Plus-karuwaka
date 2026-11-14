using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRSantaKillTaskTests
{
    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, false)]
    public void GiftsFillMissingTasksWithoutReplacingExistingProgressOrTasklessRoles(bool hasTasks,
        bool counts, bool trigger, bool expected)
        => Assert.Equal(expected, SantaAbility.NeedsGiftTasks(hasTasks, counts, trigger));

    [Theory]
    [InlineData(RoleId.Santa)]
    [InlineData(RoleId.BlackSanta)]
    public void GiftsUseKillControlsWithoutPetVentOrSabotageAbilities(RoleId role)
    {
        Assert.True(SHRCrewActionAbility.UsesGiftKill(role));
        Assert.Equal(RoleTypes.Impostor, SHRRoleTypes.GetInitialRole(role));
        Assert.Equal((SHRAbilityTrigger)0, SHRCrewActionAbility.TriggerFor(role));
        Assert.False(SHRCrewActionAbility.UsesEngineer(role));
        Assert.True(SHRSamuraiRestrictions.RejectSabotage(role, true));
    }

    [Fact]
    public void BlackSantaRetainsConfiguredVentPermissionAndSharedMadmateControls()
    {
        Assert.Equal(RoleTypes.Impostor, SHRHackerMadmateAbility.ControlRoleFor(RoleId.BlackSanta, false));
        Assert.Equal(RoleTypes.Impostor, SHRHackerMadmateAbility.ControlRoleFor(RoleId.BlackSanta, true));
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.BlackSanta, false, VentilationSystem.Operation.Enter));
        Assert.False(SHRSamuraiRestrictions.RejectVent(RoleId.BlackSanta, true, VentilationSystem.Operation.Enter));
    }

    [Theory]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Impostor, false, true)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Shapeshifter, false, true)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Phantom, false, true)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Impostor, true, false)]
    [InlineData(false, AssignedTeamType.Crewmate, RoleTypes.Impostor, false, false)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Crewmate, false, false)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Engineer, false, false)]
    [InlineData(true, AssignedTeamType.Crewmate, RoleTypes.Scientist, false, false)]
    [InlineData(true, AssignedTeamType.Impostor, RoleTypes.Impostor, false, false)]
    [InlineData(true, AssignedTeamType.Neutral, RoleTypes.Phantom, false, false)]
    public void TaskExclusionOnlyAppliesToSHRCrewWithoutUsableCrewControls(bool shr, AssignedTeamType team, RoleTypes controls, bool canReturn, bool expected)
        => Assert.Equal(expected, SHRTaskPolicy.ExcludesTasks(shr, team, controls, canReturn));
}
