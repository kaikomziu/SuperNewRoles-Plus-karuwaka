using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRKillFlashTests
{
    [Theory]
    [InlineData(true, 0, 0, true)]
    [InlineData(true, 0, 5, true)]
    [InlineData(false, 5, 5, true)]
    [InlineData(false, 5, 0, false)]
    [InlineData(false, 5, 7, false)]
    public void HostFlashesEveryoneButGuestsOnlyFlashThemselves(bool host, byte source, byte viewer, bool expected)
        => Assert.Equal(expected, SHRKillFlash.ReceivesFlash(host, source, viewer));

    [Theory]
    [InlineData("/kf")]
    [InlineData(" /KF ")]
    public void KillFlashUsesTheHiddenCommandPathForHostAndGuests(string input)
    {
        var command = SHRChatCommands.Parse(input, out string argument);
        Assert.Equal(SHRChatCommands.Command.KillFlash, command);
        Assert.Equal("", argument);
        Assert.True(SHRChatCommands.IsCommand(input));
        Assert.True(SHRChatCommands.IsAllowed(command, true));
        Assert.True(SHRChatCommands.IsAllowed(command, false));
    }
}
