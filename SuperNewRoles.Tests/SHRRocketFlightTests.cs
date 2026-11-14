using SuperNewRoles.Mode;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHRRocketFlightTests
{
    [Theory]
    [InlineData(0.25f, 1.5f)]
    [InlineData(1f, 6f)]
    [InlineData(10f, 20f)]
    public void FlightUsesNormalRocketSpeedAndStopsAtTheDestination(float elapsed, float expected)
        => Assert.Equal(expected, SHRRocketFlight.Height(0f, 20f, elapsed));

    [Theory]
    [InlineData(-10f, 10f, 18f)]
    [InlineData(20f, 10f, 26f)]
    public void FlightEndsAboveTheMapWithAtLeastNormalAnimationHeight(float start, float mapTop, float expected)
        => Assert.Equal(expected, SHRRocketFlight.Top(start, mapTop));

    [Fact]
    public void DifferentFrameRatesProduceTheSameFlightPosition()
    {
        float a = 0f, b = 0f;
        for (int i = 0; i < 30; i++) a += 1f / 30f;
        for (int i = 0; i < 144; i++) b += 1f / 144f;
        Assert.Equal(SHRRocketFlight.Height(0f, 20f, a), SHRRocketFlight.Height(0f, 20f, b), 3);
    }
}
