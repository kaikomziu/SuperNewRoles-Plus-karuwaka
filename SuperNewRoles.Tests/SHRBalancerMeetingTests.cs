using SuperNewRoles.Mode;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRBalancerMeetingTests
{
    [Fact]
    public void TheOriginalMeetingCannotBeReusedForTheRestart()
    {
        var state = new SHRMeetingRestartState(100);
        state.RequestResume();
        Assert.False(state.BindNewMeeting(100));
        Assert.False(state.CanResume(100, true));
        Assert.True(state.BindNewMeeting(200));
        Assert.False(state.CanResume(100, true));
        Assert.False(state.CanResume(200, false));
        Assert.True(state.CanResume(200, true));
    }

    [Fact]
    public void AnEarlyResumeMessageWaitsForTheNewMeetingAndItsIntroduction()
    {
        var state = new SHRMeetingRestartState(10);
        state.RequestResume();
        Assert.False(state.CanResume(20, true));
        Assert.True(state.BindNewMeeting(20));
        Assert.False(state.CanResume(20, false));
        Assert.True(state.CanResume(20, true));
    }

    [Fact]
    public void AnUnrelatedMeetingCannotReplaceTheRestartTarget()
    {
        var state = new SHRMeetingRestartState(10);
        Assert.True(state.BindNewMeeting(20));
        Assert.False(state.BindNewMeeting(30));
        Assert.False(state.CanResume(20, true));
        state.RequestResume();
        Assert.False(state.CanResume(30, true));
        Assert.True(state.CanResume(20, true));
    }

    [Theory]
    [InlineData(0f, ".")]
    [InlineData(0.41f, "..")]
    [InlineData(0.81f, "...")]
    [InlineData(1.21f, ".")]
    [InlineData(-1f, ".")]
    public void SynchronizationDotsRepeat(float elapsed, string expected)
        => Assert.Equal(expected, SHRBalancerMeeting.Dots(elapsed));

    [Theory]
    [InlineData(-1, 4.5f)]
    [InlineData(0, 4.5f)]
    [InlineData(100, 4.7f)]
    [InlineData(2000, 8.5f)]
    [InlineData(10000, 8.5f)]
    public void NativeIntroductionWaitAccountsForLatencyWithoutAnUnboundedBlackScreen(int ping, float expected)
        => Assert.Equal(expected, SHRBalancerMeeting.OpeningWait(ping), 3);

    [Fact]
    public void DoubleExileDisplayRequiresATieAndBothLivingCandidates()
    {
        foreach (bool tie in new[] { false, true })
        foreach (bool balancing in new[] { false, true })
        foreach (bool left in new[] { false, true })
        foreach (bool right in new[] { false, true })
            Assert.Equal(tie && balancing && left && right, SHRBalancerExile.UsesDoubleExile(tie, balancing, left, right));
        Assert.Equal("Both were ejected...<size=0>", SHRBalancerExile.FormatName("Both were ejected..."));
    }

    [Theory]
    [InlineData(RoleId.MeetingSheriff, true)]
    [InlineData(RoleId.Balancer, true)]
    [InlineData(RoleId.Moira, true)]
    [InlineData(RoleId.Sheriff, false)]
    [InlineData(RoleId.EvilGuesser, false)]
    public void OnlySelfVotingRolesReceiveTheSelfVoteInstructions(RoleId role, bool expected)
        => Assert.Equal(expected, SHRVoteAbilityInstructions.UsesSelfVote(role));
}
