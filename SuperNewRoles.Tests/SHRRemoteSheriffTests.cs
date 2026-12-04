using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Crewmate;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRRemoteSheriffTests
{
    [Theory]
    [InlineData(true, SheriffSuicideMode.Default, true, false)]
    [InlineData(false, SheriffSuicideMode.Default, false, true)]
    [InlineData(true, SheriffSuicideMode.AlwaysSuicide, true, true)]
    [InlineData(false, SheriffSuicideMode.AlwaysSuicide, false, true)]
    [InlineData(true, SheriffSuicideMode.AlwaysKill, true, false)]
    [InlineData(false, SheriffSuicideMode.AlwaysKill, true, true)]
    public void LegacyModesRetainMisfireAndSuicideOutcomes(bool correct, SheriffSuicideMode mode, bool murder, bool suicide)
        => Assert.Equal((murder, suicide), RemoteSheriffAbility.Outcomes(correct, mode));

    [Fact]
    public void RemoteSheriffHasShapeControlsWithoutTasksVentsOrSabotage()
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.RemoteSheriff));
        Assert.Equal(RoleTypes.Shapeshifter, SHRRoleTypes.GetInitialRole(RoleId.RemoteSheriff));
        Assert.True(SHRTaskPolicy.ExcludesTasks(true, AssignedTeamType.Crewmate, RoleTypes.Shapeshifter, false));
        Assert.True(SHRSamuraiRestrictions.RejectVent(RoleId.RemoteSheriff, false, VentilationSystem.Operation.Enter));
        Assert.True(SHRSamuraiRestrictions.RejectSabotage(RoleId.RemoteSheriff, false));
    }
}
