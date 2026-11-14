using System.Collections.Generic;
using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRMeetingChatNameTests
{
    [Fact]
    public void RelayedChatUsesThePlainNameOnlyWhileTheMessageIsCreated()
    {
        var steps = new List<string>();
        string name = "Player\nEvil Guesser";
        bool hidden = true;
        SHRMeetingChat.WriteRelay(() => { hidden = false; steps.Add("reveal"); },
            () => { name = "Player"; steps.Add("name"); }, () =>
            {
                Assert.False(hidden);
                Assert.Equal("Player", name);
                steps.Add("chat");
            }, () => { hidden = true; steps.Add("hide"); });
        Assert.True(hidden);
        Assert.Equal(new[] { "reveal", "name", "chat", "hide" }, steps);
    }
}
