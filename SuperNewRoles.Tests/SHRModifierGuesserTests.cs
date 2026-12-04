using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using SuperNewRoles.Roles.Modifiers;
using SuperNewRoles.Roles.Ability;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRModifierGuesserTests
{
    [Fact]
    public void ModifierAmmoUsesTheSharedRemainingCountDisplayIncludingZero()
    {
        var ability = new GuesserAbility(3, 1, false, false);
        Assert.Equal(3, SHRAbilityCountDisplay.Remaining(ability));
        ability.Count = 0;
        Assert.Equal(0, SHRAbilityCountDisplay.Remaining(ability));
    }

    [Theory]
    [InlineData(RoleId.Crewmate)]
    [InlineData(RoleId.Impostor)]
    [InlineData(RoleId.Jackal)]
    [InlineData(RoleId.Sheriff)]
    [InlineData(RoleId.RemoteSheriff)]
    public void ModifierGrantsCommandAccessWithoutChangingTheMainRole(RoleId role)
    {
        Assert.False(SHRGuesserCommands.CanUse(role));
        Assert.True(SHRGuesserCommands.CanUse(role, ModifierRoleId.ModifierGuesser));
        Assert.True(SHRGuesserCommands.CanUse(role, ModifierRoleId.ModifierGuesser | ModifierRoleId.ModifierHauntedWolf));
        Assert.False(SHRGuesserCommands.CanUse(role, ModifierRoleId.ModifierHauntedWolf));
    }

    [Theory]
    [InlineData(RoleId.NiceGuesser)]
    [InlineData(RoleId.EvilGuesser)]
    public void ExistingGuessersRemainExcludedFromModifierAssignment(RoleId role)
    {
        Assert.Contains(role, ModifierGuesser.Instance.DoNotAssignRoles);
        Assert.True(ModifierGuesser.Instance.UseTeamSpecificAssignment);
        Assert.True(SHRGuesserCommands.CanUse(role));
    }
}
