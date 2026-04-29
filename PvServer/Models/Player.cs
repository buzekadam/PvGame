using System;
using System.Collections.Generic;

namespace PvServer.Models
{
    // =========================================================================
    // Player.cs - Stores all game-related data for a single player.
    //
    // IMPORTANT DESIGN NOTE FOR STUDENTS:
    // This class contains ONLY game data (HP, inventory, position, etc.).
    // It does NOT contain any networking code (TcpClient, StreamReader, etc.).
    // This separation makes the class easy to test with unit tests.
    // =========================================================================

    /// <summary>
    /// Holds all the game state for one player: stats, inventory, position, etc.
    /// </summary>
    public class Player
    {
        // --- Identity ---
        public string Name { get; set; } = "Adventurer";

        // --- Position ---
        public string CurrentRoomId { get; set; } = "dungeon_cell";
        public Room? CurrentRoom { get; set; }

        // --- Inventory ---
        public List<string> Inventory { get; set; } = new List<string>();
        public int MaxInventory { get; set; } = 10;

        // --- Combat Stats ---
        public int Hp { get; set; } = 50;
        public int MaxHp { get; set; } = 50;
        public int BaseAttack { get; set; } = 5;
        public int BaseDefense { get; set; } = 2;
        public int Gold { get; set; } = 10;

        // --- Temporary Buffs ---
        public int AttackBuff { get; set; } = 0;
        public int AttackBuffTurns { get; set; } = 0;

        // --- Progress ---
        public bool IsGameCompleted { get; set; } = false;

        // --- Dialog State (tracks which NPC/dialog node the player is talking to) ---
        public string? ActiveDialogNpcId { get; set; }
        public string? ActiveDialogNodeId { get; set; }

        // -----------------------------------------------------------------
        // Calculates total attack power including weapon bonuses and buffs.
        // We loop through the player's inventory and add up attack bonuses.
        // -----------------------------------------------------------------
        public int GetTotalAttack(Dictionary<string, Item> allItems)
        {
            // Safety check: if the items dictionary is null, just return base
            if (allItems == null) return BaseAttack + AttackBuff;

            int total = BaseAttack + AttackBuff;
            foreach (string itemId in Inventory)
            {
                // Check if the item exists in the database before accessing it
                if (allItems.ContainsKey(itemId))
                {
                    total += allItems[itemId].AttackBonus;
                }
            }
            return total;
        }

        // -----------------------------------------------------------------
        // Calculates total defense including armor bonuses.
        // -----------------------------------------------------------------
        public int GetTotalDefense(Dictionary<string, Item> allItems)
        {
            if (allItems == null) return BaseDefense;

            int total = BaseDefense;
            foreach (string itemId in Inventory)
            {
                if (allItems.ContainsKey(itemId))
                {
                    total += allItems[itemId].DefenseBonus;
                }
            }
            return total;
        }
    }
}
