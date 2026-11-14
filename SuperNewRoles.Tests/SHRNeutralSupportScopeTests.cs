using System.Linq;
using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Neutral;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNeutralSupportScopeTests
{
    [Theory]
    [InlineData(RoleId.Frankenstein)]
    [InlineData(RoleId.Owl)]
    public void ExcludedBodyTransportRolesStayUnavailableInSHR(RoleId role)
    {
        Assert.False(SHRRoleTypes.HasImplementedSupport(role));
        Assert.False(SHRRoleTypes.IsSupported(role));
        Assert.False(SHRRoleTypes.ShouldShowInSettings(role, true));
        Assert.True(SHRRoleTypes.ShouldShowInSettings(role, false));
    }

    [Fact]
    public void PigTeamAssignsThreeDistinctSupportedNonKillingMembers()
    {
        var team = (TheThreeLittlePigs)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TheThreeLittlePigs));
        Assert.Equal(3, team.TeamSize);
        Assert.Equal(team.TeamSize, team.MemberRoleIds.Count);
        Assert.Equal(team.TeamSize, team.MemberRoleIds.Distinct().Count());
        Assert.Equal(new[] { RoleId.TheFirstLittlePig, RoleId.TheSecondLittlePig, RoleId.TheThirdLittlePig }, team.MemberRoleIds);
        foreach (var member in team.MemberRoleIds)
        {
            Assert.True(SHRRoleTypes.HasImplementedSupport(member));
            Assert.False(SHRNeutralRoleAbility.UsesImpostorControls(member));
            Assert.Equal(RoleTypes.Crewmate, SHRRoleTypes.GetInitialRole(member));
        }
    }
}
