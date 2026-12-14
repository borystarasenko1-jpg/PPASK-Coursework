namespace BuildingControl.Components.Controls
{
    public interface IActuator
    {
        string Name { get; }
        bool IsOn { get; }
        void TurnOn();
        void TurnOff();
    }
}