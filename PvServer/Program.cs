using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace PvServer
{
    // =========================================================================
    // Program.cs - The entry point of the MUD server application.
    // =========================================================================

    class Program
    {
        static async Task Main(string[] args)
        {
            // Set the working directory to where the .exe is located,
            // so that Data/ files are found correctly regardless of
            // how the application is launched.
            string? exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (exeDir != null)
            {
                Directory.SetCurrentDirectory(exeDir);
            }

            // Load server configuration from JSON file
            Config config = Config.Load("Data/server_config.json");

            // Create and start the server
            Server server = new Server(config);
            await server.StartAsync();
        }
    }
}
