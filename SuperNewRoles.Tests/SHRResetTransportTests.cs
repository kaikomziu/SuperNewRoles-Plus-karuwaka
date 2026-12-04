using System;
using System.Collections.Generic;
using System.Linq;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRResetTransportTests
{
    [Fact]
    public void ResetRunsBeforeRestorationAndOnlyWhileTheRequestIsCurrent()
    {
        var scheduled = new List<(Action Action, float Delay)>();
        var calls = new List<string> { "settings" };
        bool current = true;
        SHRResetTransport.ScheduleStages(() => current, () => calls.Add("reset"), () => calls.Add("restore"),
            (action, delay) => scheduled.Add((action, delay)));
        Assert.Equal(new[] { "settings" }, calls);
        Assert.Equal(new[] { 0.2f, 1.2f }, scheduled.Select(item => item.Delay));
        scheduled[0].Action();
        Assert.Equal(new[] { "settings", "reset" }, calls);
        current = false;
        scheduled[1].Action();
        Assert.Equal(new[] { "settings", "reset" }, calls);
    }

    [Fact]
    public void ReplacedRequestsCannotResetOrRestoreTheNewRequest()
    {
        var scheduled = new List<Action>();
        var calls = new List<string>();
        int generation = 1;
        SHRResetTransport.ScheduleStages(() => generation == 1, () => calls.Add("old reset"), () => calls.Add("old restore"),
            (action, _) => scheduled.Add(action));
        generation = 2;
        SHRResetTransport.ScheduleStages(() => generation == 2, () => calls.Add("new reset"), () => calls.Add("new restore"),
            (action, _) => scheduled.Add(action));
        foreach (var action in scheduled) action();
        Assert.Equal(new[] { "new reset", "new restore" }, calls);
    }
}
