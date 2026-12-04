using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRAdditionalCommandsTests
{
    [Theory]
    [InlineData("/welcome", "Welcome")]
    [InlineData("/WLC", "Welcome")]
    [InlineData("/version", "Version")]
    [InlineData("/v", "Version")]
    [InlineData("/allroles", "AllRoles")]
    [InlineData("/ar 2 mp", "AllRoles")]
    [InlineData("/getsettings", "Settings")]
    [InlineData("/gs", "Settings")]
    [InlineData("/winners", "Winners")]
    [InlineData("/w", "Winners")]
    [InlineData("/say hello", "Say")]
    [InlineData("/M", "MyRole")]
    [InlineData("/myrole", "MyRole")]
    public void LegacyAliasesReachTheNewCommands(string text, string expected)
        => Assert.Equal(expected, SHRChatCommands.Parse(text, out _).ToString());

    [Fact]
    public void GuestsCannotUseHostAnnouncementsButCanReadTheirOwnRole()
    {
        Assert.False(SHRChatCommands.IsAllowed(SHRChatCommands.Command.Say, false));
        Assert.True(SHRChatCommands.IsAllowed(SHRChatCommands.Command.Say, true));
        Assert.True(SHRChatCommands.IsAllowed(SHRChatCommands.Command.MyRole, false));
        Assert.True(SHRChatCommands.IsAllowed(SHRChatCommands.Command.MyRole, true));
        Assert.Equal(SHRChatCommands.Command.Say, SHRChatCommands.Parse("/say  お知らせ\n次の行", out var text));
        Assert.Equal("お知らせ\n次の行", text);
    }

    [Theory]
    [InlineData("", 1f, false)]
    [InlineData("2 mp", 2f, true)]
    [InlineData("0 MYP", 0f, true)]
    [InlineData("0.25 myplayer", 0.25f, true)]
    public void AllRolesSupportsIntervalsAndPersonalDelivery(string input, float interval, bool personal)
    {
        Assert.True(SHRChatCommands.TryAllRolesArguments(input, out var actualInterval, out var actualPersonal));
        Assert.Equal(interval, actualInterval);
        Assert.Equal(personal, actualPersonal);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-1")]
    [InlineData("2 unknown")]
    [InlineData("2 mp extra")]
    public void InvalidIntervalsCannotScheduleRoleReplies(string input)
        => Assert.False(SHRChatCommands.TryAllRolesArguments(input, out _, out _));
}
