using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PvServer.Models;

namespace PvServer
{
    // =========================================================================
    // WorldStateSave.cs - Tracks and persists DYNAMIC changes to the game world.
    //
    // THE PROBLEM:
    //   When the server restarts, rooms reload from the original JSON files.
    //   This means items that were picked up reappear, and killed NPCs respawn.
    //   If a player already has the item in their inventory, it gets DUPLICATED.
    //
    // THE SOLUTION:
    //   We track every change that happens to the world during gameplay:
    //     - Which items were removed from which rooms
    //     - Which items were added to which rooms (e.g., dropped by a player)
    //     - Which NPCs were killed
    //     - Which rooms were unlocked
    //   On server restart, we first load the base data from JSON, and then
    //   we APPLY these tracked changes on top to restore the correct state.
    //
    // HOW IT WORKS (step by step):
    //   1. Server starts → loads base world from JSON files
    //   2. Server loads world_state.json (if it exists)
    //   3. Server applies the saved changes (removes picked-up items, etc.)
    //   4. During gameplay, GameEngine records every change via Record...() methods
    //   5. When a player disconnects (or periodically), the state is saved
    // =========================================================================

    /// <summary>
    /// Data class that holds all dynamic changes to the world.
    /// This is what gets saved to and loaded from world_state.json.
    /// </summary>
    public class WorldStateData
    {
        // For each room, which items were REMOVED compared to the base JSON.
        // Key = room ID, Value = list of item IDs that were taken/removed.
        // Example: { "dungeon_cell": ["key"] } means the key was picked up.
        public Dictionary<string, List<string>> RemovedItems { get; set; }
            = new Dictionary<string, List<string>>();

        // For each room, which items were ADDED (e.g., dropped by a player or loot).
        // Key = room ID, Value = list of item IDs that were added.
        public Dictionary<string, List<string>> AddedItems { get; set; }
            = new Dictionary<string, List<string>>();

        // List of NPC IDs that have been killed/defeated.
        // Example: ["goblin", "orc"] means those NPCs are permanently dead.
        public List<string> DefeatedNpcs { get; set; } = new List<string>();

        // List of room IDs that have been unlocked.
        // Example: ["library", "main_gate"]
        public List<string> UnlockedRooms { get; set; } = new List<string>();
    }

    /// <summary>
    /// Manages saving, loading, and applying the dynamic world state.
    /// </summary>
    public class WorldStateSave
    {
        private readonly string _savePath;
        private readonly string _filePath;

        // The current tracked state (lives in memory, gets saved to disk)
        private WorldStateData _state = new WorldStateData();

        public WorldStateSave(string savePath)
        {
            _savePath = savePath;
            _filePath = Path.Combine(savePath, "world_state.json");

            if (!Directory.Exists(savePath))
            {
                Directory.CreateDirectory(savePath);
            }
        }

        // =================================================================
        // RECORDING CHANGES - called by GameEngine when things happen
        // =================================================================

        /// <summary>
        /// Records that an item was removed from a room (e.g., player picked it up).
        /// </summary>
        public void RecordItemRemovedFromRoom(string roomId, string itemId)
        {
            if (string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(itemId)) return;

            // Add to removed list
            if (!_state.RemovedItems.ContainsKey(roomId))
                _state.RemovedItems[roomId] = new List<string>();
            _state.RemovedItems[roomId].Add(itemId);

            // If this item was previously added to this room, cancel them out
            if (_state.AddedItems.ContainsKey(roomId))
                _state.AddedItems[roomId].Remove(itemId);
        }

        /// <summary>
        /// Records that an item was added to a room (e.g., player dropped it, or loot fell).
        /// </summary>
        public void RecordItemAddedToRoom(string roomId, string itemId)
        {
            if (string.IsNullOrEmpty(roomId) || string.IsNullOrEmpty(itemId)) return;

            // If this item was previously tracked as removed, cancel them out
            if (_state.RemovedItems.ContainsKey(roomId) && _state.RemovedItems[roomId].Contains(itemId))
            {
                _state.RemovedItems[roomId].Remove(itemId);
                return;
            }

            // Otherwise, track it as a newly added item
            if (!_state.AddedItems.ContainsKey(roomId))
                _state.AddedItems[roomId] = new List<string>();
            _state.AddedItems[roomId].Add(itemId);
        }

        /// <summary>
        /// Records that an NPC was defeated (killed).
        /// </summary>
        public void RecordNpcDefeated(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            if (!_state.DefeatedNpcs.Contains(npcId))
                _state.DefeatedNpcs.Add(npcId);
        }

        /// <summary>
        /// Records that a locked room was unlocked.
        /// </summary>
        public void RecordRoomUnlocked(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return;
            if (!_state.UnlockedRooms.Contains(roomId))
                _state.UnlockedRooms.Add(roomId);
        }

        // =================================================================
        // SAVING AND LOADING - persist the state to disk
        // =================================================================

        /// <summary>
        /// Saves the current world state to world_state.json.
        /// Called when a player disconnects and when the server shuts down.
        /// </summary>
        public void Save()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_state, options);
                File.WriteAllText(_filePath, json);
                Console.WriteLine("[WORLD STATE] Saved successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WORLD STATE ERROR] Failed to save: {ex.Message}");
            }
        }

        /// <summary>
        /// Loads the world state from world_state.json.
        /// Returns true if a saved state was found and loaded.
        /// </summary>
        public bool Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                    WorldStateData? loaded = JsonSerializer.Deserialize<WorldStateData>(json, options);
                    if (loaded != null)
                    {
                        _state = loaded;
                        Console.WriteLine("[WORLD STATE] Loaded previous state from disk.");
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WORLD STATE ERROR] Failed to load: {ex.Message}");
            }
            return false;
        }

        // =================================================================
        // APPLYING STATE - modifies the loaded world to match saved state
        // =================================================================

        /// <summary>
        /// Applies the saved world state onto the freshly loaded WorldData.
        /// This is the KEY method that prevents item duplication and NPC respawning.
        ///
        /// Call this ONCE, right after GameWorld.LoadAll(), before any players connect.
        /// </summary>
        public void ApplyToWorld(WorldData world)
        {
            if (world == null) return;

            // --- 1. Remove items that were picked up ---
            foreach (var pair in _state.RemovedItems)
            {
                string roomId = pair.Key;
                if (!world.Rooms.ContainsKey(roomId)) continue;

                Room room = world.Rooms[roomId];
                foreach (string itemId in pair.Value)
                {
                    // Remove one instance of this item from the room
                    room.Items.Remove(itemId);
                }
            }

            // --- 2. Add items that were dropped or appeared as loot ---
            foreach (var pair in _state.AddedItems)
            {
                string roomId = pair.Key;
                if (!world.Rooms.ContainsKey(roomId)) continue;

                Room room = world.Rooms[roomId];
                foreach (string itemId in pair.Value)
                {
                    room.Items.Add(itemId);
                }
            }

            // --- 3. Mark defeated NPCs as dead ---
            foreach (string npcId in _state.DefeatedNpcs)
            {
                if (world.Npcs.ContainsKey(npcId))
                {
                    world.Npcs[npcId].IsAlive = false;
                    world.Npcs[npcId].Hp = 0;
                }

                // Also remove them from room NPC lists
                foreach (var room in world.Rooms.Values)
                {
                    room.NpcIds.Remove(npcId);
                }
            }

            // --- 4. Unlock rooms that were previously unlocked ---
            foreach (string roomId in _state.UnlockedRooms)
            {
                if (world.Rooms.ContainsKey(roomId))
                {
                    world.Rooms[roomId].IsLocked = false;
                }
            }

            Console.WriteLine("[WORLD STATE] Applied to world successfully.");
        }
    }
}
