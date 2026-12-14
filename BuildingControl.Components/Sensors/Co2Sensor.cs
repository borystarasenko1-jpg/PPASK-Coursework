namespace BuildingControl.Components.Sensors
{
    // Датчик концентрації вуглекислого газу (CO2), ppm
    public sealed class Co2Sensor : Sensor<double>
    {
        public Co2Sensor() : base(450.0)
        {
        }
    }
}
