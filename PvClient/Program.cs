using System;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PvClient
{
    // =========================================================================
    // MUD Client - Connects to the server, displays output, sends commands.
    // Uses colored console output for better readability.
    // =========================================================================

    class Program
    {
        static async Task Main(string[] args)
        {
            string ip = "127.0.0.1";
            int port = 5000;

            // Load client config if available
            try
            {
                if (File.Exists("client_config.json"))
                {
                    string json = File.ReadAllText("client_config.json");
                    var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    var cfg = JsonSerializer.Deserialize<ClientConfig>(json, opts);
                    if (cfg != null) { ip = cfg.ServerIp ?? ip; if (cfg.ServerPort > 0) port = cfg.ServerPort; }
                }
            }
            catch { /* Use defaults */ }

            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.Title = "MUD Client - Castle Dungeon";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("===================================");
            Console.WriteLine("   MUD Client - Castle Dungeon");
            Console.WriteLine("===================================");
            Console.ResetColor();
            Console.WriteLine($"Connecting to {ip}:{port}...\n");

            TcpClient client = new TcpClient();
            try { await client.ConnectAsync(ip, port); }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Cannot connect: {ex.Message}");
                Console.ResetColor();
                Console.WriteLine("Press Enter to exit...");
                Console.ReadLine();
                return;
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("Connected!\n");
            Console.ResetColor();

            var reader = new StreamReader(client.GetStream());
            var writer = new StreamWriter(client.GetStream()) { AutoFlush = true };
            var cts = new CancellationTokenSource();

            // Background task: receive messages from server
            var receiveTask = Task.Run(async () =>
            {
                try
                {
                    while (!cts.Token.IsCancellationRequested)
                    {
                        string? line = await reader.ReadLineAsync();
                        if (line == null) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine("\nServer closed the connection."); Console.ResetColor(); cts.Cancel(); break; }
                        PrintColored(line);
                    }
                }
                catch { if (!cts.Token.IsCancellationRequested) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine("\nConnection lost."); Console.ResetColor(); cts.Cancel(); } }
            });

            // Main thread: read user input and send to server
            try
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    string? input = Console.ReadLine();
                    if (input == null || cts.Token.IsCancellationRequested) break;
                    if (input.ToLower() == "quit" || input.ToLower() == "exit") { Console.WriteLine("Disconnecting..."); break; }
                    try { await writer.WriteLineAsync(input); }
                    catch { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine("Failed to send command."); Console.ResetColor(); break; }
                }
            }
            catch { }

            cts.Cancel(); client.Close();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("\nDisconnected. Press Enter to exit...");
            Console.ResetColor();
            Console.ReadLine();
        }

        static void PrintColored(string line)
        {
            if (line.StartsWith("[Shout]") || line.StartsWith("[Room]")) Console.ForegroundColor = ConsoleColor.Yellow;
            else if (line.StartsWith("---") || line.StartsWith("===")) Console.ForegroundColor = ConsoleColor.Cyan;
            else if (line.Contains("CONGRATULATIONS") || line.Contains("completed")) Console.ForegroundColor = ConsoleColor.Green;
            else if (line.Contains("defeated") || line.Contains("damage")) Console.ForegroundColor = ConsoleColor.Red;
            else if (line.Contains("picked up") || line.Contains("bought") || line.Contains("gained")) Console.ForegroundColor = ConsoleColor.Green;
            else if (line.TrimStart().StartsWith(")") || (line.Contains(")") && line.TrimStart().Length > 0 && char.IsDigit(line.TrimStart()[0]))) Console.ForegroundColor = ConsoleColor.Magenta;
            else Console.ResetColor();
            Console.WriteLine(line);
            Console.ResetColor();
        }
    }

    class ClientConfig
    {
        public string? ServerIp { get; set; }
        public int ServerPort { get; set; }
        public int TimeoutSeconds { get; set; }
    }
}
