using System.Text;

namespace BuildingControl
{
    internal static class Program
    {
        // Запуск: dotnet run [host] [port]  (за замовчуванням 127.0.0.1 1883)
        private static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string host = args.Length > 0 ? args[0] : "127.0.0.1";
            int port = args.Length > 1 && int.TryParse(args[1], out int p) ? p : 1883;

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            Console.WriteLine("Симулятор «Система керування будівлею». Брокер {0}:{1}. Ctrl+C — зупинка.", host, port);
            try
            {
                await new Simulator(host, port).RunAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Симулятор зупинено.");
            }
        }
    }
}
