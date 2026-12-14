namespace BuildingControl.Components.Monitoring
{
    public enum LimitState
    {
        Normal,
        Low,    // нижче за мінімум
        High    // вище за максимум
    }

    // Перевірка показання на допустимі межі
    public static class LimitChecker
    {
        public static LimitState Check(double value, double? min, double? max)
        {
            if (max.HasValue && value > max.Value)
            {
                return LimitState.High;
            }
            if (min.HasValue && value < min.Value)
            {
                return LimitState.Low;
            }
            return LimitState.Normal;
        }

        // Перевірка самих меж, які задає технічний спеціаліст
        public static string? ValidateLimits(double? min, double? max, double rangeLow, double rangeHigh)
        {
            if (min.HasValue && (min < rangeLow || min > rangeHigh))
            {
                return $"Мінімум має бути в межах {rangeLow}…{rangeHigh}";
            }
            if (max.HasValue && (max < rangeLow || max > rangeHigh))
            {
                return $"Максимум має бути в межах {rangeLow}…{rangeHigh}";
            }
            if (min.HasValue && max.HasValue && min >= max)
            {
                return "Мінімум має бути меншим за максимум";
            }
            return null;
        }
    }
}
