using BuildingControl.Components.Controls;

namespace BuildingControl.Tests;

public class HysteresisControllerTests
{
    private static HysteresisController Heating() =>
        new("heating", new Device("Опалення"), "Температура", "°C", 19, 22, onWhenAbove: false,
            supportsSetpoints: true, minSetpoint: 10, maxSetpoint: 30);

    private static HysteresisController Ventilation() =>
        new("ventilation", new Device("Вентиляція"), "Вологість", "%", 62, 50, onWhenAbove: true,
            supportsSetpoints: true, minSetpoint: 20, maxSetpoint: 90);

    [Fact]
    public void Heating_TurnsOn_BelowOnLevel_AndOff_AboveOffLevel()
    {
        HysteresisController c = Heating();
        Assert.NotNull(c.Evaluate(18.9));
        Assert.True(c.Actuator.IsOn);
        Assert.Null(c.Evaluate(21.0));          // всередині зони гістерезису — без змін
        Assert.True(c.Actuator.IsOn);
        Assert.NotNull(c.Evaluate(22.0));
        Assert.False(c.Actuator.IsOn);
    }

    [Fact]
    public void Ventilation_TurnsOn_AboveOnLevel()
    {
        HysteresisController c = Ventilation();
        Assert.Null(c.Evaluate(55));
        Assert.False(c.Actuator.IsOn);
        Assert.NotNull(c.Evaluate(63));
        Assert.True(c.Actuator.IsOn);
        Assert.Null(c.Evaluate(51));
        Assert.NotNull(c.Evaluate(50));
        Assert.False(c.Actuator.IsOn);
    }

    [Fact]
    public void Ventilation_WorksByCo2Demand_WhenHumidityIsNormal()
    {
        HysteresisController c = Ventilation();
        var co2 = new HysteresisDemand(HysteresisDemand.Co2OnLevel, HysteresisDemand.Co2OffLevel);
        Assert.Null(c.Evaluate(45, co2.Update(900)));
        Assert.NotNull(c.Evaluate(45, co2.Update(1000)));
        Assert.True(c.Actuator.IsOn);
        Assert.Null(c.Evaluate(45, co2.Update(900)));       // зона гістерезису CO₂ — працює далі
        Assert.True(c.Actuator.IsOn);
        Assert.NotNull(c.Evaluate(45, co2.Update(800)));
        Assert.False(c.Actuator.IsOn);
    }

    [Fact]
    public void Co2Demand_DoesNotOverrideManualMode()
    {
        HysteresisController c = Ventilation();
        c.SetMode(ControlMode.Manual);
        Assert.Null(c.Evaluate(45, demand: true));
        Assert.False(c.Actuator.IsOn);
    }

    [Fact]
    public void ManualCommand_IsRejected_InAutoMode()
    {
        HysteresisController c = Heating();
        Assert.Null(c.SetManualState(true, out string? error));
        Assert.NotNull(error);
        Assert.False(c.Actuator.IsOn);
    }

    [Fact]
    public void ManualMode_IgnoresAutomaticRegulation()
    {
        HysteresisController c = Heating();
        c.SetMode(ControlMode.Manual);
        Assert.NotNull(c.SetManualState(true, out string? error));
        Assert.Null(error);
        Assert.Null(c.Evaluate(28));            // в авто це вимкнуло б опалення
        Assert.True(c.Actuator.IsOn);
    }

    [Theory]
    [InlineData(22, 19)]       // рівень увімкнення вище за рівень вимкнення — неправильний напрям
    [InlineData(20, 20)]       // нульовий гістерезис
    [InlineData(5, 22)]        // поза допустимим діапазоном 10…30
    [InlineData(19, 35)]
    [InlineData(double.NaN, 22)]
    public void InvalidSetpoints_AreRejected(double on, double off)
    {
        HysteresisController c = Heating();
        Assert.NotNull(c.SetSetpoints(on, off));
        Assert.Equal(19, c.OnLevel);
        Assert.Equal(22, c.OffLevel);
    }

    [Fact]
    public void ValidSetpoints_AreApplied()
    {
        HysteresisController c = Heating();
        Assert.Null(c.SetSetpoints(20, 23.5));
        Assert.Equal(20, c.OnLevel);
        Assert.Equal(23.5, c.OffLevel);
    }

    [Fact]
    public void StaticValidation_ChecksDirection_ForAboveController()
    {
        Assert.Null(HysteresisController.ValidateSetpoints(true, 20, 90, "%", 65, 55));
        Assert.NotNull(HysteresisController.ValidateSetpoints(true, 20, 90, "%", 55, 65));
    }
}
