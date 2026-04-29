using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PvServer.Models;

namespace PvServer
{
    // =========================================================================
    // PlayerSave.cs - Saves and loads player progress to/from JSON files.
    //
    // Each player has ONE save file stored on the server, identified by
    // their username. The file contains:
    //   - Authentication data (password hash + salt)
    //   - Game state (position, inventory, HP, gold, etc.)
    //
    // IMPORTANT: Passwords are NEVER stored in plain text!
    // See AuthService.cs for an explanation of how hashing works.
    // =========================================================================

    public class PlayerSave
    {
        private readonly string _savePath;

        public PlayerSave(string savePath)
        {
            _savePath = savePath;
            if (!Directory.Exists(_savePath))
            {
                Directory.CreateDirectory(_savePath);
            }
        }

        /// <summary>
        /// Saves the current state of a player to a JSON file.
        /// </summary>
        public void Save(Player player)
        {
            // Safety check: don't save if the player has no name
            if (string.IsNullOrWhiteSpace(player.Name)) return;

            try
            {
                // When saving, we must PRESERVE the existing password hash and salt.
                // The player's credentials don't change during gameplay, but if we
                // create a new SaveData without them, we'd lose the login info!
                SaveData? existing = Load(player.Name);

                var data = new SaveData
                {
                    Name = player.Name,
                    PasswordHash = existing?.PasswordHash ?? "",
                    PasswordSalt = existing?.PasswordSalt ?? "",
                    CurrentRoomId = player.CurrentRoom?.Id ?? player.CurrentRoomId,
                    Inventory = player.Inventory,
                    Hp = player.Hp,
                    MaxHp = player.MaxHp,
                    BaseAttack = player.BaseAttack,
                    BaseDefense = player.BaseDefense,
                    Gold = player.Gold,
                    IsGameCompleted = player.IsGameCompleted
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(data, options);
                File.WriteAllText(GetFilePath(player.Name), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SAVE ERROR] Cannot save player {player.Name}: {ex.Message}");
            }
        }

        /// <summary>
        /// Loads a saved player state. Returns null if no save exists.
        /// </summary>
        public SaveData? Load(string playerName)
        {
            if (string.IsNullOrWhiteSpace(playerName)) return null;

            try
            {
                string path = GetFilePath(playerName);
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<SaveData>(json, options);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LOAD ERROR] Cannot load player {playerName}: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// Applies loaded save data onto a Player object.
        /// </summary>
        public void ApplyToPlayer(Player player, SaveData data, Dictionary<string, Room> rooms)
        {
            if (data == null || player == null) return;

            player.CurrentRoomId = data.CurrentRoomId;
            player.Inventory = data.Inventory ?? new List<string>();
            player.Hp = data.Hp;
            player.MaxHp = data.MaxHp;
            player.BaseAttack = data.BaseAttack;
            player.BaseDefense = data.BaseDefense;
            player.Gold = data.Gold;
            player.IsGameCompleted = data.IsGameCompleted;

            // Try to place the player in their saved room
            if (rooms != null && rooms.ContainsKey(data.CurrentRoomId))
            {
                player.CurrentRoom = rooms[data.CurrentRoomId];
            }
        }

        /// <summary>
        /// Records that a player completed the game (for the leaderboard).
        /// </summary>
        public void SaveCompletion(string playerName)
        {
            try
            {
                string statsPath = Path.Combine(_savePath, "stats.json");
                var stats = new List<CompletionRecord>();

                if (File.Exists(statsPath))
                {
                    string json = File.ReadAllText(statsPath);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    stats = JsonSerializer.Deserialize<List<CompletionRecord>>(json, options)
                        ?? new List<CompletionRecord>();
                }

                stats.Add(new CompletionRecord
                {
                    PlayerName = playerName,
                    CompletedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });

                var writeOptions = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(statsPath, JsonSerializer.Serialize(stats, writeOptions));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[STATS ERROR] {ex.Message}");
            }
        }

        /// <summary>
        /// Loads the completion leaderboard.
        /// </summary>
        public List<CompletionRecord> LoadStats()
        {
            try
            {
                string statsPath = Path.Combine(_savePath, "stats.json");
                if (File.Exists(statsPath))
                {
                    string json = File.ReadAllText(statsPath);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    return JsonSerializer.Deserialize<List<CompletionRecord>>(json, options)
                        ?? new List<CompletionRecord>();
                }
            }
            catch (Exception) { }
            return new List<CompletionRecord>();
        }

        private string GetFilePath(string playerName)
        {
            return Path.Combine(_savePath, $"{playerName.ToLower()}.json");
        }
    }

    // Data class for saving/loading player state (including authentication).
    // This is what gets serialized to/from JSON on disk.
    public class SaveData
    {
        // --- Authentication fields ---
        public string Name { get; set; } = "";
        public string PasswordHash { get; set; } = "";  // The hashed password (NEVER plain text!)
        public string PasswordSalt { get; set; } = "";  // The unique salt used for this player

        // --- Game state fields ---
        public string CurrentRoomId { get; set; } = "dungeon_cell";
        public List<string> Inventory { get; set; } = new List<string>();
        public int Hp { get; set; } = 50;
        public int MaxHp { get; set; } = 50;
        public int BaseAttack { get; set; } = 5;
        public int BaseDefense { get; set; } = 2;
        public int Gold { get; set; } = 10;
        public bool IsGameCompleted { get; set; } = false;
    }

    public class CompletionRecord
    {
        public string PlayerName { get; set; } = "";
        public string CompletedAt { get; set; } = "";
    }
}
