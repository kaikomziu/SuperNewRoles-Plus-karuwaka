using System;
using System.Collections.Generic;
using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using Xunit;
namespace SuperNewRoles.Tests;
public class SHRPhantomCancellationTests
{
    [Fact]
    public void RejectedInputStillAcknowledgesAnimationBeforeHostReadinessCheck()
    {
        var steps = new List<string>();
        SHRAbilityTriggerPatches.RunPhantomInput(() =>
        {
            steps.Add("host not spawned");
            return false;
        }, accepted => Assert.False(accepted), () => steps.Add("acknowledge and schedule appear"));
        Assert.Equal(new[] { "acknowledge and schedule appear", "host not spawned" }, steps);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AbilityRunsBeforeAtomicNativeReset(bool accepted)
    {
        var steps = new List<string>();
        SHRAbilityTriggerPatches.RunPhantomInput(() => { steps.Add("ability"); return accepted; }, result =>
        {
            Assert.Equal(accepted, result);
            SHRPlayerOptions.WriteResetSequence(true, true, RoleTypes.Phantom,
                () => steps.Add("options"), role => steps.Add(role.ToString()),
                () => steps.Add("kill"), () => steps.Add("button"), () => steps.Add("restore"));
        });
        Assert.Equal(new[] { "ability", "options", "Impostor", "Phantom", "kill", "button", "restore" }, steps);
    }
    [Fact]
    public void FailureStillResetsButton()
    {
        bool reset = false;
        Assert.Throws<InvalidOperationException>(() => SHRAbilityTriggerPatches.RunPhantomInput(
            () => throw new InvalidOperationException(), accepted => { Assert.False(accepted); reset = true; }));
        Assert.True(reset);
    }
    [Fact]
    public void EmploymentDoesNotRestorePhantom()
    {
        RoleTypes current = RoleTypes.Phantom;
        var roles = new List<RoleTypes>();
        SHRAbilityTriggerPatches.RunPhantomInput(() => { current = RoleTypes.Crewmate; return true; }, _ =>
            SHRPlayerOptions.WriteResetSequence(true, false, current, () => { }, roles.Add, () => { }, () => { }, () => { }));
        Assert.Equal(new[] { RoleTypes.Impostor, RoleTypes.Crewmate }, roles);
    }
    [Theory]
    [InlineData((byte)0, 30f, 60f, 30f)]
    [InlineData((byte)1, 5f, 60f, 67.88f)]
    [InlineData((byte)2, 2f, 60f, 62f)]
    [InlineData((byte)0, -1f, 60f, 0f)]
    public void CannonInputCooldownIncludesAllPhases(byte phase, float remaining, float cooldown, float expected)
        => Assert.Equal(expected, SHRWaveCannonController.InputCooldownFor(phase, remaining, cooldown), 3);
}
