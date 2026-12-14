namespace BuildingControl.Components.Controls
{
    // Виконавчий механізм із двома станами: увімкнено / вимкнено
    public sealed class Device : IActuator
    {
        public string Name { get; }
        public bool IsOn { get; private set; }

        public Device(string name)
        {
            Name = name;
        }

        public void TurnOn()
        {
            IsOn = true;
        }

        public void TurnOff()
        {
            IsOn = false;
        }
    }
}
