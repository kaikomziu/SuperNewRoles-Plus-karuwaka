using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNeutralProgressTests
{
    [Theory]
    [InlineData(true, RoleId.Safecracker, true, false, true)]
    [InlineData(true, RoleId.Workperson, true, false, true)]
    [InlineData(false, RoleId.Safecracker, true, false, false)]
    [InlineData(false, RoleId.Workperson, true, false, false)]
    [InlineData(true, RoleId.SatsumaAndImo, false, false, false)]
    [InlineData(true, RoleId.Sheriff, true, false, false)]
    [InlineData(true, RoleId.Safecracker, false, false, false)]
    [InlineData(true, RoleId.Crewmate, true, true, true)]
    public void PersonalTaskProgressCanBeShownWithoutCountingTowardCrewVictory(bool shr, RoleId role,
        bool trigger, bool crewCount, bool shown)
        => Assert.Equal(shown, SHRTaskPolicy.ShowsProgress(shr, role, trigger, crewCount));
}
