using System.Collections.Generic;

namespace PvServer.Models
{
    // =========================================================================
    // Shop.cs - Represents a shop run by an NPC.
    // Players can buy items from the shop and sell their items back.
    // =========================================================================

    /// <summary>
    /// A shop with items for sale and a buy-back multiplier.
    /// </summary>
    public class Shop
    {
        // Display name of the shop (e.g., "Martha's Kitchen")
        public string Name { get; set; } = "";

        // List of items available for purchase
        public List<ShopItem> SellItems { get; set; } = new List<ShopItem>();

        // When the player sells an item, they get: item.Value * BuyMultiplier gold.
        // For example, 0.5 means they get 50% of the item's value.
        public double BuyMultiplier { get; set; } = 0.5;
    }

    /// <summary>
    /// A single item listing in a shop with its price.
    /// </summary>
    public class ShopItem
    {
        // The ID of the item being sold
        public string ItemId { get; set; } = "";

        // How much gold this item costs
        public int Price { get; set; }
    }
}
