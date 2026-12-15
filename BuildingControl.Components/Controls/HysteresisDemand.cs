namespace BuildingControl.Components.Controls
{
    // Додаткова вимога увімкнути механізм за іншим параметром (наприклад, вентиляція за CO₂).
    // Має власний гістерезис: активна від OnLevel і до зниження до OffLevel.
    public sealed class HysteresisDemand
    {
        public const double Co2OnLevel = 1000;    // ppm
        public const double Co2OffLevel = 800;    // ppm

        public double OnLevel { get; }
        public double OffLevel { get; }
        public bool IsActive { get; private set; }

        public HysteresisDemand(double onLevel, double offLevel)
        {
            if (onLevel <= offLevel)
            {
                throw new ArgumentException("Рівень вмикання має бути більшим за рівень вимикання");
            }
            OnLevel = onLevel;
            OffLevel = offLevel;
        }

        public bool Update(double value)
        {
            if (value >= OnLevel)
            {
                IsActive = true;
            }
            else if (value <= OffLevel)
            {
                IsActive = false;
            }
            return IsActive;
        }
    }
}
