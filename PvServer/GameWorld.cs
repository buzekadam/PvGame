using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PvServer.Models;

namespace PvServer
{
    // =========================================================================
    // GameWorld.cs - Loads ALL game data from external JSON files.
    //
    // This is the "data layer" of our application. It reads:
    //   - world.json  -> rooms and their connections
    //   - items.json  -> item definitions
    //   - npcs.json   -> NPC definitions
    //   - dialogs.json -> dialog trees for conversations
    //   - shops.json  -> shop inventories
    //
    // WHY external files? So we can change the game world without recompiling!
    // =========================================================================

    public static class GameWorld
    {
        // --- Helper classes for JSON deserialization ---
        // These match the structure of the JSON files so the deserializer
        // can automatically convert JSON into C# objects.

        private class WorldFile
        {
            public string StartRoom { get; set; } = "dungeon_cell";
            public Dictionary<string, RoomData> Rooms { get; set; } = new Dictionary<string, RoomData>();
        }

        private class RoomData
        {
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
            public List<string> Items { get; set; } = new List<string>();
            public List<string> Npcs { get; set; } = new List<string>();
            public Dictionary<string, string> Exits { get; set; } = new Dictionary<string, string>();
            public bool IsLocked { get; set; }
            public LockCondition? LockCondition { get; set; }
        }

        private class ItemsFile { public Dictionary<string, Item> Items { get; set; } = new Dictionary<string, Item>(); }
        private class NpcsFile { public Dictionary<string, NpcData> Npcs { get; set; } = new Dictionary<string, NpcData>(); }
        private class DialogsFile { public Dictionary<string, DialogTree> Dialogs { get; set; } = new Dictionary<string, DialogTree>(); }
        private class ShopsFile { public Dictionary<string, Shop> Shops { get; set; } = new Dictionary<string, Shop>(); }

        private class NpcData
        {
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
            public int Hp { get; set; }
            public int MaxHp { get; set; }
            public int Attack { get; set; }
            public int Defense { get; set; }
            public bool IsHostile { get; set; }
            public bool IsShopkeeper { get; set; }
            public string? ShopId { get; set; }
            public string? DialogId { get; set; }
            public List<string> Loot { get; set; } = new List<string>();
            public int GoldDrop { get; set; }
            public string RoomId { get; set; } = "";
        }

        /// <summary>
        /// Loads the complete game world from all JSON data files.
        /// Returns a WorldData object containing all rooms, items, NPCs, etc.
        /// </summary>
        public static WorldData LoadAll(string dataPath)
        {
            var result = new WorldData();
            var jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            // --- Load Items ---
            LoadJsonFile(Path.Combine(dataPath, "items.json"), jsonOptions, (ItemsFile data) =>
            {
                if (data?.Items != null)
                {
                    foreach (var pair in data.Items)
                    {
                        pair.Value.Id = pair.Key;
                        result.Items[pair.Key] = pair.Value;
                    }
                }
            });

            // --- Load NPCs ---
            LoadJsonFile(Path.Combine(dataPath, "npcs.json"), jsonOptions, (NpcsFile data) =>
            {
                if (data?.Npcs != null)
                {
                    foreach (var pair in data.Npcs)
                    {
                        result.Npcs[pair.Key] = new Npc
                        {
                            Id = pair.Key,
                            Name = pair.Value.Name,
                            Description = pair.Value.Description,
                            Hp = pair.Value.Hp,
                            MaxHp = pair.Value.MaxHp,
                            Attack = pair.Value.Attack,
                            Defense = pair.Value.Defense,
                            IsHostile = pair.Value.IsHostile,
                            IsShopkeeper = pair.Value.IsShopkeeper,
                            ShopId = pair.Value.ShopId,
                            DialogId = pair.Value.DialogId,
                            Loot = pair.Value.Loot ?? new List<string>(),
                            GoldDrop = pair.Value.GoldDrop,
                            RoomId = pair.Value.RoomId,
                            IsAlive = true
                        };
                    }
                }
            });

            // --- Load Dialogs ---
            LoadJsonFile(Path.Combine(dataPath, "dialogs.json"), jsonOptions, (DialogsFile data) =>
            {
                if (data?.Dialogs != null) result.Dialogs = data.Dialogs;
            });

            // --- Load Shops ---
            LoadJsonFile(Path.Combine(dataPath, "shops.json"), jsonOptions, (ShopsFile data) =>
            {
                if (data?.Shops != null) result.Shops = data.Shops;
            });

            // --- Load Rooms ---
            string worldPath = Path.Combine(dataPath, "world.json");
            if (!File.Exists(worldPath))
            {
                Console.WriteLine($"[ERROR] File {worldPath} not found!");
                var fallback = new Room { Id = "dungeon_cell", Name = "The Void", Description = "world.json is missing." };
                result.Rooms["dungeon_cell"] = fallback;
                result.StartRoomId = "dungeon_cell";
                return result;
            }

            string worldJson = File.ReadAllText(worldPath);
            WorldFile worldFile = JsonSerializer.Deserialize<WorldFile>(worldJson, jsonOptions)
                ?? new WorldFile();
            result.StartRoomId = worldFile.StartRoom;

            // PASS 1: Create all room objects
            foreach (var pair in worldFile.Rooms)
            {
                result.Rooms[pair.Key] = new Room
                {
                    Id = pair.Key,
                    Name = pair.Value.Name,
                    Description = pair.Value.Description,
                    Items = pair.Value.Items ?? new List<string>(),
                    NpcIds = pair.Value.Npcs ?? new List<string>(),
                    IsLocked = pair.Value.IsLocked,
                    LockCondition = pair.Value.LockCondition
                };
            }

            // PASS 2: Link exits between rooms
            // We need two passes because room A might exit to room B,
            // but room B might not have been created yet during pass 1.
            foreach (var pair in worldFile.Rooms)
            {
                Room currentRoom = result.Rooms[pair.Key];
                if (pair.Value.Exits != null)
                {
                    foreach (var exit in pair.Value.Exits)
                    {
                        if (result.Rooms.ContainsKey(exit.Value))
                        {
                            currentRoom.Exits[exit.Key] = result.Rooms[exit.Value];
                        }
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Helper method to load and deserialize a JSON file safely.
        /// If the file is missing or corrupt, it just logs a warning and continues.
        /// </summary>
        private static void LoadJsonFile<T>(string path, JsonSerializerOptions options, Action<T> onLoaded)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    T? data = JsonSerializer.Deserialize<T>(json, options);
                    if (data != null) onLoaded(data);
                }
                else
                {
                    Console.WriteLine($"[WARNING] Data file not found: {path}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Failed to load {path}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Holds ALL loaded game data: rooms, items, NPCs, dialogs, and shops.
    /// This is passed to the GameEngine so it has everything it needs.
    /// </summary>
    public class WorldData
    {
        public Dictionary<string, Room> Rooms { get; set; } = new Dictionary<string, Room>();
        public Dictionary<string, Item> Items { get; set; } = new Dictionary<string, Item>();
        public Dictionary<string, Npc> Npcs { get; set; } = new Dictionary<string, Npc>();
        public Dictionary<string, DialogTree> Dialogs { get; set; } = new Dictionary<string, DialogTree>();
        public Dictionary<string, Shop> Shops { get; set; } = new Dictionary<string, Shop>();
        public string StartRoomId { get; set; } = "dungeon_cell";
    }
}
