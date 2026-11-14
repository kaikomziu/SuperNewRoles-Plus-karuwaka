using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRSquidTests
{
    [Theory]
    [InlineData(RoleId.Impostor)]
    [InlineData(RoleId.Jackal)]
    [InlineData(RoleId.Sheriff)]
    public void VigilanceGuardsDifferentKillingTeamsButNotOverKiller(RoleId attacker)
    {
        Assert.True(SHRSquidAbility.GuardsAgainst(true, attacker));
        Assert.False(SHRSquidAbility.GuardsAgainst(false, attacker));
        Assert.False(SHRSquidAbility.GuardsAgainst(true, RoleId.OverKiller));
    }

    [Fact]
    public void GuardConsumptionStartsCooldownWithoutASecondEffectExpiry()
    {
        var timer = new SHRCrewEffectTimer();
        timer.Reset(0f, 20f);
        Assert.False(timer.Activate(19f, 10f));
        Assert.True(timer.Activate(20f, 10f));
        timer.Reset(23f, 20f);
        Assert.False(timer.Active);
        Assert.False(timer.Expire(30f, 20f));
        Assert.Equal(13f, timer.Remaining(30f));
        Assert.False(timer.Activate(42f, 10f));
        Assert.True(timer.Activate(43f, 10f));
    }

    [Theory]
    [InlineData(VentilationSystem.Operation.Enter, true)]
    [InlineData(VentilationSystem.Operation.Move, true)]
    [InlineData(VentilationSystem.Operation.Exit, false)]
    public void NativeEngineerVentInputUsesAbilityRecovery(VentilationSystem.Operation operation, bool rejected)
    {
        Assert.Equal(rejected, SHRSamuraiRestrictions.RejectVent(RoleId.Squid, false, operation));
        Assert.True(SHRVentRecovery.UsesOwnerReplay(RoleId.Squid));
    }
}
