using System.Collections.Generic;

namespace PvServer.Models
{
    // =========================================================================
    // Npc.cs - Represents a Non-Player Character (NPC) in the game.
    // NPCs can be friendly (shopkeepers, quest givers) or hostile (enemies).
    // =========================================================================

    /// <summary>
    /// A non-player character. Can be talked to, fought, or traded with.
    /// </summary>
    public class Npc
    {
        // Unique identifier (e.g., "goblin", "cook")
        public string Id { get; set; } = "";

        // Display name (e.g., "Goblin Scout")
        public string Name { get; set; } = "";

        // Description shown when the player examines the NPC
        public string Description { get; set; } = "";

        // Current hit points (0 = dead)
        public int Hp { get; set; }

        // Maximum hit points
        public int MaxHp { get; set; }

        // How much damage this NPC deals per attack
        public int Attack { get; set; }

        // How much damage this NPC can absorb per hit
        public int Defense { get; set; }

        // Whether this NPC will fight the player
        public bool IsHostile { get; set; }

        // Whether this NPC runs a shop
        public bool IsShopkeeper { get; set; }

        // ID of the shop this NPC runs (null if not a shopkeeper)
        public string? ShopId { get; set; }

        // ID of the dialog tree for conversations (null if NPC can't talk)
        public string? DialogId { get; set; }

        // List of item IDs dropped when the NPC is defeated
        public List<string> Loot { get; set; } = new List<string>();

        // Gold dropped when the NPC is defeated
        public int GoldDrop { get; set; }

        // Which room this NPC belongs to
        public string RoomId { get; set; } = "";

        // Whether this NPC is still alive (dead NPCs disappear)
        public bool IsAlive { get; set; } = true;
    }
}
