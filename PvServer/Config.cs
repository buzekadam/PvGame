using System;
using System.IO;
using System.Text.Json;

namespace PvServer
{
    // =========================================================================
    // Config.cs - Loads server settings from a JSON file.
    //
    // WHY? We don't want to hard-code values like the port number.
    // By loading from a file, we can change settings without recompiling.
    // =========================================================================

    public class Config
    {
        public int Port { get; set; } = 5000;
        public int MaxPlayers { get; set; } = 20;
        public string DataPath { get; set; } = "Data";
        public string SavePath { get; set; } = "Saves";
        public string LogPath { get; set; } = "Logs";
        public bool DebugMode { get; set; } = false;
        public int AutoSaveIntervalSeconds { get; set; } = 300;

        /// <summary>
        /// Loads config from a JSON file. If the file is missing or broken,
        /// returns a Config object with all default values.
        /// This is an example of DEFENSIVE PROGRAMMING - we never crash.
        /// </summary>
        public static Config Load(string path = "Data/server_config.json")
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    Config? loaded = JsonSerializer.Deserialize<Config>(json, options);
                    if (loaded != null)
                    {
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CONFIG] Error loading config: {ex.Message}");
            }

            Console.WriteLine("[CONFIG] Using default settings.");
            return new Config();
        }
    }
}
