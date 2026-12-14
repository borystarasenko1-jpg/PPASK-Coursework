using BuildingControl.Components.Monitoring;

namespace BuildingControl.Tests;

public class LimitCheckerTests
{
    [Theory]
    [InlineData(22.0, LimitState.Normal)]
    [InlineData(27.0, LimitState.Normal)]    // межа включно — ще норма
    [InlineData(27.1, LimitState.High)]
    [InlineData(15.9, LimitState.Low)]
    public void Check_ReturnsState(double value, LimitState expected)
    {
        Assert.Equal(expected, LimitChecker.Check(value, 16, 27));
    }

    [Fact]
    public void Check_WithoutMinimum_NeverLow()
    {
        Assert.Equal(LimitState.Normal, LimitChecker.Check(-100, null, 1200));
        Assert.Equal(LimitState.High, LimitChecker.Check(1300, null, 1200));
    }

    [Theory]
    [InlineData(30.0, 20.0)]    // мінімум більший за максимум
    [InlineData(-50.0, 20.0)]   // поза фізичним діапазоном
    [InlineData(10.0, 80.0)]
    public void ValidateLimits_RejectsWrongValues(double min, double max)
    {
        Assert.NotNull(LimitChecker.ValidateLimits(min, max, -20, 60));
    }

    [Fact]
    public void ValidateLimits_AcceptsCorrectAndEmpty()
    {
        Assert.Null(LimitChecker.ValidateLimits(16, 27, -20, 60));
        Assert.Null(LimitChecker.ValidateLimits(null, 1200, 300, 5000));
    }
}
