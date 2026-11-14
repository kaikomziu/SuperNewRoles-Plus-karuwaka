using System;
using System.Collections.Generic;
using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPhantomCancellationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PendingPhantomInputIsCancelledBeforeSuccessfulOrRejectedAbilities(bool accepted)
    {
        var steps = new List<string>();
        var roles = new List<RoleTypes>();
        SHRAbilityTriggerPatches.RunPhantomInput(() =>
        {
            SHRAbilityTriggerPatches.WritePhantomCancellation(roles.Add);
            steps.Add("cancel");
        }, () =>
        {
            Assert.Equal(new[] { RoleTypes.Impostor, RoleTypes.Phantom }, roles);
            steps.Add("activate");
            return accepted;
        }, result => { Assert.Equal(accepted, result); steps.Add("cooldown"); });
        Assert.Equal(new[] { "cancel", "activate", "cooldown" }, steps);
    }

    [Fact]
    public void AnAbilityFailureStillResetsTheInputCooldown()
    {
        bool cancelled = false, reset = false;
        Assert.Throws<InvalidOperationException>(() => SHRAbilityTriggerPatches.RunPhantomInput(
            () => cancelled = true, () => throw new InvalidOperationException(), accepted =>
            {
                Assert.True(cancelled);
                Assert.False(accepted);
                reset = true;
            }));
        Assert.True(reset);
    }

    [Fact]
    public void EmploymentCanChangeToCrewmateAfterPhantomCancellation()
    {
        var roles = new List<RoleTypes>();
        SHRAbilityTriggerPatches.RunPhantomInput(
            () => SHRAbilityTriggerPatches.WritePhantomCancellation(roles.Add),
            () => { roles.Add(RoleTypes.Crewmate); return true; }, _ => { });
        Assert.Equal(new[] { RoleTypes.Impostor, RoleTypes.Phantom, RoleTypes.Crewmate }, roles);
    }

    [Theory]
    [InlineData((byte)0, 30f, 60f, 30f)]
    [InlineData((byte)1, 5f, 60f, 67.88f)]
    [InlineData((byte)2, 2f, 60f, 62f)]
    [InlineData((byte)0, -1f, 60f, 0f)]
    public void CannonInputCooldownIncludesChargingFiringAndTheConfiguredCooldown(byte phase, float remaining, float cooldown, float expected)
        => Assert.Equal(expected, SHRWaveCannonController.InputCooldownFor(phase, remaining, cooldown), 3);
}
