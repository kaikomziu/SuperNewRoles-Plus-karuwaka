using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRDoubleKillTriggerTests
{
    [Fact]
    public void FirstPressWaitsAndExecutesOnlyOneSingleAfterTheWindow()
    {
        var trigger = new SHRDoubleKillTrigger<string>();
        Assert.Equal((SHRDoubleKillAction.Waiting, (string)null), trigger.Press("first", 10f));
        Assert.Null(trigger.Expire(10.49f));
        Assert.Null(trigger.Expire(10.5f));
        Assert.Equal("first", trigger.Expire(10.51f));
        Assert.Null(trigger.Expire(20f));
    }

    [Theory]
    [InlineData("first", 10.1f)]
    [InlineData("second", 10.1f)]
    [InlineData("first", 10.5f)]
    public void DoublePressUsesTheFirstTargetAndCancelsThePendingKill(string next, float now)
    {
        var trigger = new SHRDoubleKillTrigger<string>();
        trigger.Press("first", 10f);
        Assert.Equal((SHRDoubleKillAction.Double, "first"), trigger.Press(next, now));
        Assert.Null(trigger.Expire(20f));
    }

    [Fact]
    public void ASecondPacketAfterTheDeadlineResolvesTheSingleInsteadOfCreatingAMadmate()
    {
        var trigger = new SHRDoubleKillTrigger<string>();
        trigger.Press("first", 10f);
        Assert.Equal((SHRDoubleKillAction.Single, "first"), trigger.Press("second", 10.51f));
        Assert.Null(trigger.Expire(20f));
    }

    [Fact]
    public void MeetingDeathAndDetachCancellationLeaveNoDeferredAttack()
    {
        var trigger = new SHRDoubleKillTrigger<string>();
        trigger.Press("first", 10f);
        trigger.Cancel();
        Assert.Null(trigger.Expire(20f));
        Assert.Equal((SHRDoubleKillAction.Waiting, (string)null), trigger.Press("next", 21f));
        Assert.Equal("next", trigger.Expire(22f));
    }

    [Fact]
    public void ACompletedDoubleDoesNotTreatTheThirdPressAsAnotherDouble()
    {
        var trigger = new SHRDoubleKillTrigger<string>();
        trigger.Press("first", 10f);
        trigger.Press("first", 10.1f);
        Assert.Equal((SHRDoubleKillAction.Waiting, (string)null), trigger.Press("next", 10.2f));
        Assert.Equal("next", trigger.Expire(11f));
    }
}
