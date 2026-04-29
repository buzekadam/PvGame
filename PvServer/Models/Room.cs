using System.Collections.Generic;

namespace PvServer.Models
{
    // =========================================================================
    // Room.cs - Represents a single room (location) in the game world.
    // Each room has a name, description, exits to other rooms, items, and NPCs.
    // =========================================================================

    /// <summary>
    /// A room is a location the player can visit. Rooms are connected by exits.
    /// </summary>
    public class Room
    {
        // Unique identifier for this room (e.g., "dungeon_cell")
        public string Id { get; set; } = "";

        // Display name shown to the player (e.g., "Dark Dungeon Cell")
        public string Name { get; set; } = "";

        // Description of what the player sees when entering or looking around
        public string Description { get; set; } = "";

        // Dictionary mapping direction names (e.g., "north") to connected Room objects
        public Dictionary<string, Room> Exits { get; set; } = new Dictionary<string, Room>();

        // List of item IDs that are currently on the ground in this room
        public List<string> Items { get; set; } = new List<string>();

        // List of NPC IDs that are present in this room
        public List<string> NpcIds { get; set; } = new List<string>();

        // Whether this room is locked (player needs to meet a condition to enter)
        public bool IsLocked { get; set; } = false;

        // The condition that must be met to unlock this room (null if not locked)
        public LockCondition? LockCondition { get; set; }
    }

    /// <summary>
    /// Describes the condition needed to unlock a locked room.
    /// For example: "You need a key" or "You need the royal seal AND the magic crystal."
    /// </summary>
    public class LockCondition
    {
        // Type of lock: "item" (single item needed) or "items" (multiple items needed)
        public string Type { get; set; } = "item";

        // The single item ID required (when Type == "item")
        public string? RequiredItem { get; set; }

        // Multiple item IDs required (when Type == "items")
        public List<string>? RequiredItems { get; set; }

        // Message shown to the player when they try to enter without the required item(s)
        public string Message { get; set; } = "This path is locked.";
    }
}
