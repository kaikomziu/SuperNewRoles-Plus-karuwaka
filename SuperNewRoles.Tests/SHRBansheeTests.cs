using AmongUs.GameOptions;
using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.HelpMenus;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRBansheeTests
{
    [Theory]
    [InlineData(false, true, 10f, true, 0f, 10f)]
    [InlineData(true, true, 10f, true, 0f, 0f)]
    [InlineData(true, true, 0f, true, 20f, 0f)]
    [InlineData(true, false, 0f, true, 20f, 20f)]
    [InlineData(true, true, 8f, false, 0f, 8f)]
    [InlineData(false, false, 0f, false, 0f, 0f)]
    public void KillInputShowsTheNextAvailableActionWithoutBlockingAnIndependentCooldown(
        bool normalKill, bool canRelease, float release, bool canKill, float kill, float expected)
        => Assert.Equal(expected, SHRBansheeAbility.InputCooldown(normalKill, canRelease, release, canKill, kill));

    [Theory]
    [InlineData(false, "Banshee.Description.SHR")]
    [InlineData(true, "Banshee.Description.SHR.NormalKill")]
    public void HelpAndRoleInfoSelectTheDescriptionForTheNormalKillOption(bool enabled, string expected)
        => Assert.Equal(expected, RoleDetailMenu.GetDescriptionKey("Banshee", true, _ => true, enabled));

    [Fact]
    public void NormalModeKeepsItsExistingDescriptionEvenWithNormalKillEnabled()
        => Assert.Equal("Banshee.Description", RoleDetailMenu.GetDescriptionKey("Banshee", false, _ => true, true));

    [Fact]
    public void BansheeUsesPhantomControls()
    {
        Assert.True(SHRRoleTypes.HasImplementedSupport(RoleId.Banshee));
        Assert.Equal(RoleTypes.Phantom, SHRRoleTypes.GetInitialRole(RoleId.Banshee));
    }

    [Fact]
    public void ReleaseDoesNotRestartTheIndependentlyRunningWhisperCooldown()
    {
        var clock = new SHRBansheeCooldowns();
        clock.Reset(0f, 10f, 10f);
        Assert.Equal(1f, clock.Remaining(9f, false));
        clock.Released(10f, 25f);
        Assert.Equal(0f, clock.Remaining(10f, true));
        Assert.Equal(25f, clock.Remaining(10f, false));
    }

    [Fact]
    public void ResolvingWhisperKeepsTheReleaseDeadlineInsteadOfAddingAnotherCooldown()
    {
        var clock = new SHRBansheeCooldowns();
        clock.Reset(0f, 0f, 0f);
        clock.Released(10f, 25f);
        clock.Whispered(12f, 10f);
        Assert.Equal(10f, clock.Remaining(12f, true));
        Assert.Equal(23f, clock.Remaining(12f, false));
        Assert.Equal(0f, clock.Remaining(36f, false));
    }

    [Fact]
    public void NormalKillAndMeetingResetBothAbilityDeadlines()
    {
        var clock = new SHRBansheeCooldowns();
        clock.Reset(0f, 0f, 0f);
        clock.Released(0f, 25f);
        clock.Whispered(5f, 10f);
        clock.Reset(20f, 25f, 10f);
        Assert.Equal(25f, clock.Remaining(20f, false));
        Assert.Equal(10f, clock.Remaining(20f, true));
    }
}
