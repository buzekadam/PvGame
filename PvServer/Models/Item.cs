namespace PvServer.Models
{
    // =========================================================================
    // Item.cs - Represents an item that exists in the game world.
    // Items can be weapons, armor, consumables, quest items, keys, or misc.
    // =========================================================================

    /// <summary>
    /// An item the player can pick up, use, buy, or sell.
    /// </summary>
    public class Item
    {
        // Unique identifier (e.g., "sword", "health_potion")
        public string Id { get; set; } = "";

        // Display name (e.g., "Steel Sword")
        public string Name { get; set; } = "";

        // Description shown when inspecting the item
        public string Description { get; set; } = "";

        // Item category: "weapon", "armor", "consumable", "quest", "key", "misc"
        public string Type { get; set; } = "misc";

        // How much this item is worth in gold (used for trading)
        public int Value { get; set; }

        // Bonus to the player's attack stat (only for weapons)
        public int AttackBonus { get; set; }

        // Bonus to the player's defense stat (only for armor)
        public int DefenseBonus { get; set; }

        // Special effect when the item is used (null if item can't be used)
        public ItemEffect? Effect { get; set; }
    }

    /// <summary>
    /// Describes what happens when a consumable item is used.
    /// </summary>
    public class ItemEffect
    {
        // Effect type: "heal", "buff_attack", "permanent_attack"
        public string Type { get; set; } = "";

        // How strong the effect is (e.g., heal 30 HP, or +5 attack)
        public int Amount { get; set; }

        // How many combat turns the effect lasts (only for buffs)
        public int Duration { get; set; }
    }
}
