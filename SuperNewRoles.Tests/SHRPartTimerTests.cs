using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPartTimerTests
{
    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, true)]
    [InlineData(false, false, true, true)]
    public void SHRMeetingStateUsesHostAuthorityWhileNormalModeKeepsOwnerAuthority(bool shr, bool host, bool owner, bool expected)
        => Assert.Equal(expected, PartTimerAbility.RunsMeetingLogic(shr, host, owner));

    [Theory]
    [InlineData(3, 3, false, false, 2)]
    [InlineData(1, 3, false, false, 0)]
    [InlineData(0, 3, true, false, 0)]
    [InlineData(1, 3, true, false, 1)]
    [InlineData(1, 3, true, true, 3)]
    [InlineData(0, 3, true, true, 3)]
    [InlineData(10, 2, true, true, 2)]
    [InlineData(1, 0, true, true, 0)]
    public void EmployerDeathRestoresTheConfiguredUnemploymentGraceWithoutAnExtraTurn(int remaining, int configured, bool employed, bool employerDied, int expected)
        => Assert.Equal(expected, PartTimerAbility.AdvanceDeathTurns(remaining, configured, employed, employerDied));
}
