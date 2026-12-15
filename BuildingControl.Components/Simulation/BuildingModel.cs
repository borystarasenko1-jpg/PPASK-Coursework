namespace BuildingControl.Components.Simulation
{
    // Спрощена теплова та вологісна модель приміщення.
    // Кожен крок (2 с) показання змінюються під дією зовнішніх умов і увімкнених механізмів.
    public sealed class BuildingModel
    {
        private readonly Random _random;
        private int _step;

        public double Temperature { get; private set; } = 20.5;   // °C
        public double Humidity { get; private set; } = 52;        // %
        public double Co2 { get; private set; } = 600;            // ppm
        public bool Motion { get; private set; }
        public Scenario Scenario { get; set; } = Scenario.Normal;

        public BuildingModel(int seed = 12)
        {
            _random = new Random(seed);
        }

        public double OutdoorTemperature => 6 + 3 * Math.Sin(_step / 60.0);

        public void Step(bool heatingOn, bool ventilationOn)
        {
            _step++;

            // Присутність людей: періоди руху і тиші
            Motion = Scenario == Scenario.HighCo2 || (_step / 5) % 3 != 2;

            // Температура: тепловтрати назовні, нагрів опаленням, вентиляція трохи охолоджує
            double dT = -0.025 * (Temperature - OutdoorTemperature);
            if (heatingOn) dT += 0.75;
            if (ventilationOn) dT -= 0.1;
            if (Scenario == Scenario.Overheat) dT += 1.2;
            if (Scenario == Scenario.Cold) dT -= 1.0;
            Temperature = Math.Round(Clamp(Temperature + dT + Noise(0.1), -10, 50), 1);

            // Вологість: люди і побут додають вологу, вентиляція її виводить.
            // Нижче 50 % осушення слабшає: повітря не стає сухішим за припливне (близько 35 %)
            double dH = Motion ? 0.9 : 0.4;
            if (ventilationOn) dH -= 1.9 * Clamp((Humidity - 35) / 15, 0, 1);
            if (Scenario == Scenario.HighHumidity) dH += 2.5;
            Humidity = Math.Round(Clamp(Humidity + dH + Noise(0.3), 15, 98), 0);

            // CO2: дихання людей, вентиляція і природна інфільтрація
            double dC = Motion ? 18 : 4;
            if (Scenario == Scenario.HighCo2) dC += 70;
            if (ventilationOn) dC -= 45;
            dC -= 0.01 * (Co2 - 420);
            Co2 = Math.Round(Clamp(Co2 + dC + Noise(5), 400, 5000), 0);
        }

        // Повернення до нормального стану після аварійного сценарію відбувається поступово, через фізику моделі
        private double Noise(double amplitude) => (_random.NextDouble() - 0.5) * 2 * amplitude;

        private static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
    }
}
