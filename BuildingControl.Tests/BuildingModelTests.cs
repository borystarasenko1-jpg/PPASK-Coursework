using BuildingControl.Components.Simulation;

namespace BuildingControl.Tests;

public class BuildingModelTests
{
    [Fact]
    public void Heating_RaisesTemperature()
    {
        var withHeat = new BuildingModel();
        var noHeat = new BuildingModel();
        for (int i = 0; i < 20; i++)
        {
            withHeat.Step(heatingOn: true, ventilationOn: false);
            noHeat.Step(heatingOn: false, ventilationOn: false);
        }
        Assert.True(withHeat.Temperature > noHeat.Temperature);
    }

    [Fact]
    public void Ventilation_LowersCo2AndHumidity()
    {
        var vent = new BuildingModel();
        var closed = new BuildingModel();
        for (int i = 0; i < 20; i++)
        {
            vent.Step(false, true);
            closed.Step(false, false);
        }
        Assert.True(vent.Co2 < closed.Co2);
        Assert.True(vent.Humidity < closed.Humidity);
    }

    [Fact]
    public void OverheatScenario_ExceedsAlarmLimit()
    {
        var model = new BuildingModel { Scenario = Scenario.Overheat };
        for (int i = 0; i < 60; i++)
        {
            model.Step(false, false);
        }
        Assert.True(model.Temperature > 27);
    }
}
