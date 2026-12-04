using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRCatTests
{
    [Theory]
    [InlineData(SchrodingersCatTeam.Madmate)]
    [InlineData(SchrodingersCatTeam.Friends)]
    [InlineData(SchrodingersCatTeam.PavlovFriends)]
    public void KillEnabledCatsReceiveKillControlsEvenOnFriendTeams(SchrodingersCatTeam team)
        => Assert.Equal(RoleTypes.Impostor, SHRCatSupport.ControlRole(team, false, true));

    [Theory]
    [InlineData(SchrodingersCatTeam.SchrodingersCat, false, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.SchrodingersCat, true, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.Crewmate, true, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.Impostor, true, RoleTypes.Impostor)]
    [InlineData(SchrodingersCatTeam.Jackal, false, RoleTypes.Impostor)]
    [InlineData(SchrodingersCatTeam.Pavlovs, false, RoleTypes.Impostor)]
    [InlineData(SchrodingersCatTeam.Madmate, true, RoleTypes.Engineer)]
    [InlineData(SchrodingersCatTeam.Madmate, false, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.Friends, true, RoleTypes.Engineer)]
    [InlineData(SchrodingersCatTeam.Friends, false, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.PavlovFriends, true, RoleTypes.Engineer)]
    public void NativeControlRoleTracksTheAdoptedTeamAndVentPermission(SchrodingersCatTeam team, bool vent, RoleTypes expected)
        => Assert.Equal(expected, SHRCatSupport.ControlRole(team, vent));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CatCanSabotageOnlyWhenItsCurrentAbilitiesAllowIt(bool canSabotage, bool rejected)
        => Assert.Equal(rejected, SHRSamuraiRestrictions.RejectSabotage(RoleId.SchrodingersCat, canSabotage));

    [Theory]
    [InlineData(SchrodingersCatTeam.Jackal, true, false, false, RoleTypes.Scientist)]
    [InlineData(SchrodingersCatTeam.Jackal, false, true, false, RoleTypes.Impostor)]
    [InlineData(SchrodingersCatTeam.Jackal, false, false, true, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.Pavlovs, true, false, false, RoleTypes.Scientist)]
    [InlineData(SchrodingersCatTeam.Pavlovs, false, false, true, RoleTypes.Impostor)]
    [InlineData(SchrodingersCatTeam.Pavlovs, false, true, false, RoleTypes.Crewmate)]
    [InlineData(SchrodingersCatTeam.SchrodingersCat, true, false, false, RoleTypes.Crewmate)]
    public void NeutralKillerViewsHideRealImpostorsAndMakeTheirOwnAlliesUntargetable(
        SchrodingersCatTeam team, bool impostor, bool jackal, bool pavlov, RoleTypes expected)
        => Assert.Equal(expected, SHRCatSupport.ViewOther(team, impostor, jackal, pavlov, RoleTypes.Crewmate));
}
