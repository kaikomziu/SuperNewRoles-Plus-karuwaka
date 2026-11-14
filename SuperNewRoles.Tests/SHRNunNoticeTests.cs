using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRNunNoticeTests
{
    [Theory]
    [InlineData(0f, true)]
    [InlineData(5.99f, true)]
    [InlineData(6f, true)]
    [InlineData(6.01f, false)]
    [InlineData(20f, false)]
    [InlineData(-1f, false)]
    public void NoticeUsesTheSixUnitPlatformSoundRange(float distance, bool expected)
        => Assert.Equal(expected, SHRNunNotice.WithinRange(distance));
}
