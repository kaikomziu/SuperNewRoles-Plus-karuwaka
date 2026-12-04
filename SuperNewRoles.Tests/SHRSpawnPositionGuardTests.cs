using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRSpawnPositionGuardTests
{
    [Theory]
    [InlineData(0, 10f, 5f, true)]
    [InlineData(127, 10f, 5f, true)]
    [InlineData(128, 10f, 5f, false)]
    [InlineData(10000, -25f, 40f, true)]
    [InlineData(10000, -25f, 39.64f, true)]
    public void WaitingAreaSnapsRemainTraceableAfterTheNormalSampleLimit(int sample, float x, float y, bool expected)
        => Assert.Equal(expected, SHRTransportTrace.ShouldLogSnap(sample, x, y));

    [Theory]
    [InlineData(-25f, 40f, true)]
    [InlineData(-25f, 39.64f, true)]
    [InlineData(-25f, 38.9f, false)]
    [InlineData(22.87f, 7.99f, false)]
    [InlineData(23.37f, 7.99f, false)]
    [InlineData(0f, 0f, false)]
    [InlineData(3f, 6f, false)]
    public void OnlyAirshipWaitingAreaIsRecovered(float x, float y, bool expected)
        => Assert.Equal(expected, SHRSpawnPositionGuard.IsAirshipWaitingPosition(x, y));
}
