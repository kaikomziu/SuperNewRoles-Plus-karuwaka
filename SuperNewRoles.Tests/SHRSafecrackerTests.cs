using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRSafecrackerTests
{
    [Theory]
    [InlineData((byte)0, false)]
    [InlineData((byte)1, false)]
    [InlineData((byte)2, false)]
    [InlineData((byte)4, true)]
    [InlineData((byte)5, false)]
    public void NativeSafeTasksRequireAirship(byte map, bool available)
    {
        Assert.Equal(available, SHRRoleTypes.IsAvailableOnMap(RoleId.Safecracker, map));
        Assert.Equal(available, SHRRoleTypes.ShouldShowInSettings(RoleId.Safecracker, true, map));
        Assert.True(SHRRoleTypes.ShouldShowInSettings(RoleId.Safecracker, false, map));
    }
    [Theory]
    [InlineData(false, false, RoleTypes.Crewmate)]
    [InlineData(true, false, RoleTypes.Engineer)]
    [InlineData(false, true, RoleTypes.Impostor)]
    [InlineData(true, true, RoleTypes.Impostor)]
    public void TaskModeRetainsCrewTasksAndOptionalVenting(bool vent, bool sabotage, RoleTypes expected)
        => Assert.Equal(expected, SHRSafecrackerAbility.RoleFor(vent, sabotage));

    [Theory]
    [InlineData(9, 50f, 5)]
    [InlineData(9, 100f, 9)]
    [InlineData(9, 5f, 1)]
    [InlineData(1, 100f, 1)]
    public void UnlockThresholdRoundsUpToACompletedTask(int total, float rate, int expected)
        => Assert.Equal(expected, SafecrackerAbility.RequiredTasks(total, rate));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SabotageCannotBeUsedBeforeTheAbilityUnlocks(bool allowed, bool rejected)
        => Assert.Equal(rejected, SHRSamuraiRestrictions.RejectSabotage(RoleId.Safecracker, allowed));
}
