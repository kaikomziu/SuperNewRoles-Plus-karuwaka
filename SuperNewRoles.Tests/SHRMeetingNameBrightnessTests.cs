using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRMeetingNameBrightnessTests
{
    [Theory]
    [InlineData(true, true, "Player(Light)")]
    [InlineData(true, false, "Player(Dark)")]
    [InlineData(false, true, "Player")]
    [InlineData(false, false, "Player")]
    public void BrightnessLabelsExistOnlyDuringMeetings(bool meeting, bool light, string expected)
        => Assert.Equal(expected, SHRMeetingNameBrightness.Format("Player", "Player", meeting, light, "Light", "Dark"));

    [Fact]
    public void RoleAndColorFormattingArePreserved()
        => Assert.Equal("<color=red>Player(Light)</color>\n<size=75%>Sheriff</size>",
            SHRMeetingNameBrightness.Format("<color=red>Player</color>\n<size=75%>Sheriff</size>", "Player", true, true, "Light", "Dark"));

    [Fact]
    public void AnnouncementTitlesAreNotChanged()
        => Assert.Equal("News", SHRMeetingNameBrightness.Format("News", "Player", true, true, "Light", "Dark"));

    [Fact]
    public void ShortNamesDoNotModifyColorTagsOrRoleText()
        => Assert.Equal("<size=75%>Crewmate</size>\n<color=#AAAAAA>A(Dark)</color>",
            SHRMeetingNameBrightness.Format("<size=75%>Crewmate</size>\n<color=#AAAAAA>A</color>", "A", true, false, "Light", "Dark"));
}
