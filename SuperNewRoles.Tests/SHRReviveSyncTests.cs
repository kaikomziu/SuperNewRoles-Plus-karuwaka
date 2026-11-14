using SuperNewRoles.Mode;
using AmongUs.GameOptions;
using System.Collections.Generic;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRReviveSyncTests
{
    [Theory]
    [InlineData(RoleTypes.Crewmate)]
    [InlineData(RoleTypes.Engineer)]
    [InlineData(RoleTypes.Impostor)]
    [InlineData(RoleTypes.Phantom)]
    public void RevivalPreservesDeadStateUntilTheLivingRoleCanRestoreCollision(RoleTypes livingRole)
    {
        var steps = new List<(RoleTypes Role, bool? Dead)>();
        System.Action finish = null;
        SHRReviveSync.WriteRestoreSequence(livingRole,
            (role, dead) => steps.Add((role, dead)), role => steps.Add((role, null)), complete => finish = complete);
        Assert.Equal(new (RoleTypes Role, bool? Dead)[]
        {
            (RoleTypes.CrewmateGhost, true),
            (livingRole, null),
        }, steps);
        Assert.NotNull(finish);
        finish();
        Assert.Equal((livingRole, (bool?)false), steps[^1]);
    }

    [Theory]
    [InlineData(true, true, true, false, true)]
    [InlineData(false, true, true, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, true, true, true, false)]
    public void NativeReviveRequiresACurrentLivingConnectedPlayer(bool connected, bool alive, bool started, bool gameOver, bool expected)
        => Assert.Equal(expected, SHRReviveSync.CanRestore(connected, alive, started, gameOver));
}
