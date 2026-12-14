using System.Globalization;

namespace BuildingControl.Web.Services
{
    public static class NumberParser
    {
        // Порожній рядок — значення відсутнє; приймаються і кома, і крапка як десятковий роздільник
        public static bool TryParse(string? text, out double? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }
            if (double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                && double.IsFinite(v))
            {
                value = v;
                return true;
            }
            return false;
        }
    }
}
