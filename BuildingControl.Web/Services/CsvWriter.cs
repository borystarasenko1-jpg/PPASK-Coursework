using System.Globalization;
using System.Text;

namespace BuildingControl.Web.Services
{
    // Формування CSV (роздільник «;», UTF-8 з BOM — коректно відкривається в Excel)
    public static class CsvWriter
    {
        public static byte[] Build(IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(';', header.Select(Escape)));
            foreach (IEnumerable<object?> row in rows)
            {
                sb.AppendLine(string.Join(';', row.Select(v => Escape(Format(v)))));
            }
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        private static string Format(object? v) => v switch
        {
            null => string.Empty,
            DateTimeOffset d => d.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            double d => d.ToString("0.###", CultureInfo.GetCultureInfo("uk-UA")),
            bool b => b ? "так" : "ні",
            _ => v.ToString() ?? string.Empty
        };

        private static string Escape(string s) =>
            s.Contains(';') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
