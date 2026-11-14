using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRMoiraTests
{
    [Fact]
    public void OrdinaryVoteDoesNotSelectSwapTargets()
    {
        var selection = new SHRMoiraSelection();
        Assert.Equal(SHRMoiraSelection.Action.Vote, selection.Receive(1, 2));
        Assert.False(selection.Armed);
        Assert.Null(selection.First);
    }

    [Fact]
    public void SelfVoteThenTwoDistinctTargetsConfirmsTheSwap()
    {
        var selection = new SHRMoiraSelection();
        Assert.Equal(SHRMoiraSelection.Action.Arm, selection.Receive(1, 1));
        Assert.Equal(SHRMoiraSelection.Action.Select, selection.Receive(1, 2));
        Assert.Equal(SHRMoiraSelection.Action.Swap, selection.Receive(1, 3));
        Assert.Equal((byte)2, selection.First);
        Assert.False(selection.Armed);
    }

    [Fact]
    public void ChoosingTheSameFirstTargetAgainClearsOnlyThatSelection()
    {
        var selection = new SHRMoiraSelection();
        selection.Receive(1, 1);
        selection.Receive(1, 2);
        Assert.Equal(SHRMoiraSelection.Action.Clear, selection.Receive(1, 2));
        Assert.True(selection.Armed);
        Assert.Null(selection.First);
        Assert.Equal(SHRMoiraSelection.Action.Select, selection.Receive(1, 3));
    }

    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)253)]
    [InlineData((byte)255)]
    public void SelfOrSkipCancelsThePendingSelection(byte target)
    {
        var selection = new SHRMoiraSelection();
        selection.Receive(1, 1);
        selection.Receive(1, 2);
        Assert.Equal(SHRMoiraSelection.Action.Cancel, selection.Receive(1, target));
        Assert.False(selection.Armed);
        Assert.Null(selection.First);
    }

    [Fact]
    public void RemovingDisconnectedHistoryKeepsTheAppliedFlagsOnTheRightPairs()
    {
        Assert.Equal(new[] { 0, 2 }, SHRMoiraVotes.RemapAppliedAfterRemoval(new[] { 0, 1, 3 }, 1));
        Assert.Equal(new[] { 0, 2 }, SHRMoiraVotes.RemapAppliedAfterRemoval(new[] { 1, 3 }, 0));
        Assert.Equal(new[] { 0, 1 }, SHRMoiraVotes.RemapAppliedAfterRemoval(new[] { 0, 1 }, 3));
    }
}
