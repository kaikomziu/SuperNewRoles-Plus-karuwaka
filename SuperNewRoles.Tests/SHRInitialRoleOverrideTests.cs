using System.Linq;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRInitialRoleOverrideTests
{
    [Fact]
    public void VanillaInitialAssignmentKeepsLaterLivingRoleChangesAvailable()
        => Assert.True(SHRRoleAssignment.InitialOverride(true));

    [Fact]
    public void ModdedInitialAssignmentKeepsTheExistingAssignmentLifecycle()
        => Assert.False(SHRRoleAssignment.InitialOverride(false));

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public void IntroRestoresViewerAndHostBeforeTheDeferredPlayers(byte viewer)
    {
        byte[] players = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        byte[] ordered = SHRRoleAssignment.InitialRestorationOrder(players, viewer, 0);
        Assert.Equal(viewer, ordered[0]);
        Assert.Equal((byte)0, ordered[1]);
        Assert.Equal(players.Length, ordered.Length);
        Assert.Equal(players.OrderBy(id => id), ordered.OrderBy(id => id));
        Assert.DoesNotContain(viewer, ordered.Skip(4));
        Assert.DoesNotContain((byte)0, ordered.Skip(4));
    }
}
