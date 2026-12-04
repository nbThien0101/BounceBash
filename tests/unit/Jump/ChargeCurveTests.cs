using BounceBash.Core;
using Xunit;

namespace BounceBash.Tests.Jump;

public class ChargeCurveTests
{
    private const float Up = 0.6f;
    private const float Down = 0.6f;

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.3f, 0.5f)]
    [InlineData(0.6f, 1f)]
    [InlineData(0.9f, 0.5f)]
    [InlineData(1.2f, 0f)]
    [InlineData(1.5f, 0.5f)]
    [InlineData(1.8f, 1f)]
    public void Q_AtPhasePoints_FollowsMinMaxMinCycle(float t, float expected)
    {
        // Act
        float q = ChargeCurve.Q(t, Up, Down);

        // Assert
        Assert.Equal(expected, q, 3);
    }

    [Fact]
    public void VerticalSpeed_AtFullCharge_EqualsJumpVerticalMax()
    {
        // Arrange
        var tuning = Tuning.GddPreset();

        // Act
        float v = ChargeCurve.VerticalSpeed(tuning.ChargeUpTime, tuning);

        // Assert
        Assert.Equal(tuning.JumpVerticalMax, v, 2);
    }

    [Fact]
    public void VerticalSpeed_AtStart_EqualsJumpVerticalMin()
    {
        var tuning = Tuning.GddPreset();

        float v = ChargeCurve.VerticalSpeed(0f, tuning);

        Assert.Equal(tuning.JumpVerticalMin, v, 2);
    }
}
