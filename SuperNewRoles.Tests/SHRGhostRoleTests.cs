using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRGhostRoleTests
{
    [Theory]
    [InlineData(AssignedTeamType.Crewmate, false, RoleTypes.CrewmateGhost)]
    [InlineData(AssignedTeamType.Neutral, false, RoleTypes.CrewmateGhost)]
    [InlineData(AssignedTeamType.Impostor, false, RoleTypes.ImpostorGhost)]
    [InlineData(AssignedTeamType.Neutral, true, RoleTypes.ImpostorGhost)]
    public void GhostRoleUsesActualTeamInsteadOfAbilityControls(AssignedTeamType team, bool impostorCat, RoleTypes expected)
        => Assert.Equal(expected, SHRMeetingChat.GhostRole(team, impostorCat));
}
