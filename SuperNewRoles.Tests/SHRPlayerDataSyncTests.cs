using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRPlayerDataSyncTests
{
    [Theory]
    [InlineData(true, true, false, false, false, false, true)]
    [InlineData(false, true, false, false, false, false, false)]
    [InlineData(true, false, false, false, false, false, false)]
    [InlineData(true, true, true, false, false, false, false)]
    [InlineData(true, true, false, true, false, false, false)]
    [InlineData(true, true, false, false, true, false, false)]
    [InlineData(true, true, false, false, false, true, false)]
    public void PerRecipientRoleDataReplacesBroadcastsOnlyDuringLiveSHRPlay(bool host, bool started, bool initial,
        bool capturing, bool intro, bool privateState, bool expected)
        => Assert.Equal(expected, SHRPlayerDataSync.ShouldRoute(host, started, initial, capturing, intro, privateState));
}
