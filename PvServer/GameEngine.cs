using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PvServer.Models;

namespace PvServer
{
    // =========================================================================
    // GameEngine.cs - The BRAIN of the game. ALL game logic lives here.
    //
    // DESIGN FOR TESTABILITY:
    //   - This class has NO networking code (no TcpClient, no StreamReader).
    //   - It takes a Player + command string, and returns a CommandResult.
    //   - The Server class handles sending those results over the network.
    //   - This means we can write unit tests that call ProcessCommand() directly!
    // =========================================================================

    /// <summary>
    /// Result of processing a command. The Server reads these fields
    /// to know what messages to send and to whom.
    /// </summary>
    public class CommandResult
    {
        public string MessageToPlayer { get; set; } = "";
        public string MessageToRoom { get; set; } = "";
        public string MessageToAll { get; set; } = "";
        public string MessageToOldRoom { get; set; } = "";
        public string? OldRoomId { get; set; }
        public bool GameCompleted { get; set; } = false;

        // When true, the Server should save the player's state and
        // gracefully close their connection after sending the message.
        public bool DisconnectRequested { get; set; } = false;
    }

    public class GameEngine
    {
        private readonly WorldData _world;
        private readonly List<Player> _allPlayers;
        private readonly PlayerSave _save;
        private readonly WorldStateSave _worldState;
        private readonly Random _random = new Random();

        public GameEngine(WorldData world, List<Player> allPlayers, PlayerSave save, WorldStateSave worldState)
        {
            _world = world;
            _allPlayers = allPlayers;
            _save = save;
            _worldState = worldState;
        }

        /// <summary>
        /// Sets a player's current room based on their CurrentRoomId.
        /// Call this after creating or loading a player.
        /// </summary>
        public void PlacePlayerInRoom(Player player)
        {
            if (_world.Rooms.ContainsKey(player.CurrentRoomId))
                player.CurrentRoom = _world.Rooms[player.CurrentRoomId];
            else if (_world.Rooms.ContainsKey(_world.StartRoomId))
            {
                player.CurrentRoom = _world.Rooms[_world.StartRoomId];
                player.CurrentRoomId = _world.StartRoomId;
            }
        }

        // =============================================================
        // MAIN ENTRY POINT - processes any command the player types
        // =============================================================
        public CommandResult ProcessCommand(Player player, string input)
        {
            if (player == null) return new CommandResult { MessageToPlayer = "Error: no player." };
            if (string.IsNullOrWhiteSpace(input)) return new CommandResult { MessageToPlayer = "" };

            // If the player is in a dialog, handle numeric input
            if (player.ActiveDialogNpcId != null)
                return HandleDialogInput(player, input.Trim());

            string[] parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string cmd = parts[0].ToLower();
            string arg = parts.Length > 1 ? parts[1].ToLower() : "";

            switch (cmd)
            {
                case "help": return CmdHelp();
                case "look": return CmdLook(player);
                case "go": return CmdGo(player, arg);
                case "take": return CmdTake(player, arg);
                case "drop": return CmdDrop(player, arg);
                case "inventory": return CmdInventory(player);
                case "use": return CmdUse(player, arg);
                case "talk": return CmdTalk(player, arg);
                case "attack": return CmdAttack(player, arg);
                case "shop": return CmdShop(player, arg);
                case "buy": return CmdBuy(player, arg);
                case "sell": return CmdSell(player, arg);
                case "say": return CmdSay(player, parts.Length > 1 ? parts[1] : "");
                case "shout": return CmdShout(player, parts.Length > 1 ? parts[1] : "");
                case "status": return CmdStatus(player);
                case "stats": return CmdStats();
                case "quit":
                case "exit":
                case "leave": return CmdQuit(player);
                default: return new CommandResult { MessageToPlayer = "Unknown command. Type 'help' for a list of commands." };
            }
        }

        // === HELP ===
        private CommandResult CmdHelp()
        {
            var sb = new StringBuilder();
            sb.AppendLine("\n=== COMMANDS ===");
            sb.AppendLine("look           - Examine the room");
            sb.AppendLine("go <direction> - Move in a direction");
            sb.AppendLine("take <item>    - Pick up an item");
            sb.AppendLine("drop <item>    - Drop an item");
            sb.AppendLine("inventory      - Show your inventory");
            sb.AppendLine("use <item>     - Use a consumable item");
            sb.AppendLine("talk <npc>     - Talk to an NPC");
            sb.AppendLine("attack <npc>   - Attack a hostile NPC");
            sb.AppendLine("shop <npc>     - Open an NPC's shop");
            sb.AppendLine("buy <item>     - Buy from a shop");
            sb.AppendLine("sell <item>    - Sell to a shop");
            sb.AppendLine("say <text>     - Say something to the room");
            sb.AppendLine("shout <text>   - Shout to everyone on the server");
            sb.AppendLine("status         - Show your stats");
            sb.AppendLine("stats          - Show the completion leaderboard");
            sb.AppendLine("quit           - Save your progress and disconnect");
            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        // === LOOK ===
        public CommandResult CmdLook(Player player)
        {
            if (player.CurrentRoom == null) return new CommandResult { MessageToPlayer = "You are nowhere." };
            var r = player.CurrentRoom;
            var sb = new StringBuilder();
            sb.AppendLine($"\n--- {r.Name} ---");
            sb.AppendLine(r.Description);

            if (r.Exits.Count > 0)
            {
                var exits = new List<string>();
                foreach (var e in r.Exits)
                    exits.Add(e.Value.IsLocked ? $"{e.Key} [locked]" : e.Key);
                sb.AppendLine("Exits: " + string.Join(", ", exits));
            }

            if (r.Items.Count > 0)
            {
                var names = new List<string>();
                foreach (var id in r.Items)
                    names.Add(_world.Items.ContainsKey(id) ? _world.Items[id].Name : id);
                sb.AppendLine("Items here: " + string.Join(", ", names));
            }

            var npcsHere = new List<string>();
            foreach (var id in r.NpcIds)
                if (_world.Npcs.ContainsKey(id) && _world.Npcs[id].IsAlive)
                    npcsHere.Add(_world.Npcs[id].Name);
            if (npcsHere.Count > 0) sb.AppendLine("NPCs here: " + string.Join(", ", npcsHere));

            var others = new List<string>();
            foreach (var p in _allPlayers)
                if (p != player && p.CurrentRoom == player.CurrentRoom)
                    others.Add(p.Name);
            if (others.Count > 0) sb.AppendLine("Other players: " + string.Join(", ", others));

            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        // === GO ===
        private CommandResult CmdGo(Player player, string direction)
        {
            if (string.IsNullOrEmpty(direction))
                return new CommandResult { MessageToPlayer = "Go where? (e.g., 'go north')" };
            if (player.CurrentRoom == null)
                return new CommandResult { MessageToPlayer = "You are nowhere." };
            if (!player.CurrentRoom.Exits.ContainsKey(direction))
                return new CommandResult { MessageToPlayer = "You can't go that way." };

            Room target = player.CurrentRoom.Exits[direction];

            // Check locked rooms (M11)
            if (target.IsLocked && target.LockCondition != null)
            {
                var lc = target.LockCondition;
                bool canPass = false;

                if (lc.Type == "item" && lc.RequiredItem != null)
                    canPass = player.Inventory.Contains(lc.RequiredItem);
                else if (lc.Type == "items" && lc.RequiredItems != null)
                    canPass = lc.RequiredItems.All(req => player.Inventory.Contains(req));

                if (!canPass) return new CommandResult { MessageToPlayer = lc.Message };
                target.IsLocked = false;

                // Record the unlock so it persists after server restart
                _worldState.RecordRoomUnlocked(target.Id);
            }

            string oldRoomId = player.CurrentRoom.Id;
            player.CurrentRoom = target;
            player.CurrentRoomId = target.Id;

            var look = CmdLook(player);
            return new CommandResult
            {
                MessageToPlayer = look.MessageToPlayer,
                MessageToOldRoom = $"{player.Name} left heading {direction}.",
                MessageToRoom = $"{player.Name} arrived.",
                OldRoomId = oldRoomId
            };
        }

        // === TAKE ===
        private CommandResult CmdTake(Player player, string itemName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(itemName))
                return new CommandResult { MessageToPlayer = "Take what?" };

            string? id = FindItemInList(player.CurrentRoom.Items, itemName);
            if (id == null) return new CommandResult { MessageToPlayer = "That item is not here." };
            if (player.Inventory.Count >= player.MaxInventory)
                return new CommandResult { MessageToPlayer = "Your inventory is full!" };

            player.CurrentRoom.Items.Remove(id);
            player.Inventory.Add(id);

            // Record this change so the item stays gone after a server restart
            _worldState.RecordItemRemovedFromRoom(player.CurrentRoom.Id, id);

            string name = GetItemName(id);
            return new CommandResult
            {
                MessageToPlayer = $"You picked up {name}.",
                MessageToRoom = $"{player.Name} picked up {name}."
            };
        }

        // === DROP ===
        private CommandResult CmdDrop(Player player, string itemName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(itemName))
                return new CommandResult { MessageToPlayer = "Drop what?" };
            string? id = FindItemInList(player.Inventory, itemName);
            if (id == null) return new CommandResult { MessageToPlayer = "You don't have that item." };

            player.Inventory.Remove(id);
            player.CurrentRoom.Items.Add(id);

            // Record this change so the dropped item persists after restart
            _worldState.RecordItemAddedToRoom(player.CurrentRoom.Id, id);

            string name = GetItemName(id);
            return new CommandResult
            {
                MessageToPlayer = $"You dropped {name}.",
                MessageToRoom = $"{player.Name} dropped {name}."
            };
        }

        // === INVENTORY ===
        private CommandResult CmdInventory(Player player)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"\n=== Inventory ({player.Inventory.Count}/{player.MaxInventory}) ===");
            if (player.Inventory.Count == 0) sb.AppendLine("Empty.");
            else foreach (var id in player.Inventory)
            {
                if (_world.Items.ContainsKey(id))
                    sb.AppendLine($"  {_world.Items[id].Name} - {_world.Items[id].Description}");
                else sb.AppendLine($"  {id}");
            }
            sb.AppendLine($"Gold: {player.Gold}");
            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        // === USE ===
        private CommandResult CmdUse(Player player, string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return new CommandResult { MessageToPlayer = "Use what?" };
            string? id = FindItemInList(player.Inventory, itemName);
            if (id == null) return new CommandResult { MessageToPlayer = "You don't have that." };
            if (!_world.Items.ContainsKey(id) || _world.Items[id].Effect == null)
                return new CommandResult { MessageToPlayer = "That item can't be used." };

            var item = _world.Items[id];
            var fx = item.Effect!;
            switch (fx.Type)
            {
                case "heal":
                    player.Hp = Math.Min(player.MaxHp, player.Hp + fx.Amount);
                    player.Inventory.Remove(id);
                    return new CommandResult { MessageToPlayer = $"You used {item.Name}. HP: {player.Hp}/{player.MaxHp}" };
                case "buff_attack":
                    player.AttackBuff = fx.Amount;
                    player.AttackBuffTurns = fx.Duration;
                    player.Inventory.Remove(id);
                    return new CommandResult { MessageToPlayer = $"You used {item.Name}. Attack +{fx.Amount} for {fx.Duration} turns." };
                case "permanent_attack":
                    player.BaseAttack += fx.Amount;
                    player.Inventory.Remove(id);
                    return new CommandResult { MessageToPlayer = $"You used {item.Name}. Attack permanently increased by {fx.Amount}!" };
                default:
                    return new CommandResult { MessageToPlayer = "That item can't be used." };
            }
        }

        // === TALK (M5 - branching dialogs) ===
        private CommandResult CmdTalk(Player player, string npcName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(npcName))
                return new CommandResult { MessageToPlayer = "Talk to whom?" };
            Npc? npc = FindNpcInRoom(player.CurrentRoom, npcName);
            if (npc == null) return new CommandResult { MessageToPlayer = "That character is not here." };
            if (npc.DialogId == null || !_world.Dialogs.ContainsKey(npc.DialogId))
                return new CommandResult { MessageToPlayer = $"{npc.Name} has nothing to say." };

            var dialog = _world.Dialogs[npc.DialogId];
            player.ActiveDialogNpcId = npc.Id;
            player.ActiveDialogNodeId = dialog.StartNode;
            string text = RenderDialogNode(dialog, dialog.StartNode);
            return new CommandResult
            {
                MessageToPlayer = text,
                MessageToRoom = $"{player.Name} is talking to {npc.Name}."
            };
        }

        private string RenderDialogNode(DialogTree dialog, string nodeId)
        {
            if (!dialog.Nodes.ContainsKey(nodeId)) return "...";
            var node = dialog.Nodes[nodeId];
            var sb = new StringBuilder();
            sb.AppendLine($"\n{node.Text}");
            for (int i = 0; i < node.Options.Count; i++)
                sb.AppendLine($"  {i + 1}) {node.Options[i].Text}");
            if (node.Options.Count > 0) sb.AppendLine("Enter your choice:");
            return sb.ToString();
        }

        private CommandResult HandleDialogInput(Player player, string input)
        {
            if (player.ActiveDialogNpcId == null || player.ActiveDialogNodeId == null)
            { player.ActiveDialogNpcId = null; return new CommandResult(); }

            if (!_world.Npcs.ContainsKey(player.ActiveDialogNpcId))
            { player.ActiveDialogNpcId = null; return new CommandResult(); }

            var npc = _world.Npcs[player.ActiveDialogNpcId];
            if (npc.DialogId == null || !_world.Dialogs.ContainsKey(npc.DialogId))
            { player.ActiveDialogNpcId = null; return new CommandResult(); }

            var dialog = _world.Dialogs[npc.DialogId];
            if (!dialog.Nodes.ContainsKey(player.ActiveDialogNodeId))
            { player.ActiveDialogNpcId = null; return new CommandResult(); }

            var node = dialog.Nodes[player.ActiveDialogNodeId];

            if (!int.TryParse(input, out int choice) || choice < 1 || choice > node.Options.Count)
                return new CommandResult { MessageToPlayer = $"Please enter a number between 1 and {node.Options.Count}." };

            var option = node.Options[choice - 1];
            if (option.NextNode == null)
            {
                player.ActiveDialogNpcId = null;
                player.ActiveDialogNodeId = null;
                return new CommandResult { MessageToPlayer = "The conversation ended." };
            }

            player.ActiveDialogNodeId = option.NextNode;
            return new CommandResult { MessageToPlayer = RenderDialogNode(dialog, option.NextNode) };
        }

        // === ATTACK (M2 - NPC combat) ===
        private CommandResult CmdAttack(Player player, string npcName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(npcName))
                return new CommandResult { MessageToPlayer = "Attack whom?" };
            Npc? npc = FindNpcInRoom(player.CurrentRoom, npcName);
            if (npc == null) return new CommandResult { MessageToPlayer = "That character is not here." };
            if (!npc.IsHostile && npc.Hp <= 0)
                return new CommandResult { MessageToPlayer = $"{npc.Name} is not an enemy." };

            var sb = new StringBuilder();

            // Player attacks NPC
            int pAtk = player.GetTotalAttack(_world.Items);
            int dmgToNpc = Math.Max(1, pAtk - npc.Defense + _random.Next(-2, 3));
            npc.Hp = Math.Max(0, npc.Hp - dmgToNpc);
            sb.AppendLine($"You attacked {npc.Name}! You dealt {dmgToNpc} damage.");

            var result = new CommandResult { MessageToRoom = $"{player.Name} is fighting {npc.Name}!" };

            if (npc.Hp <= 0)
            {
                npc.IsAlive = false;
                sb.AppendLine($"{npc.Name} has been defeated!");

                // Record that this NPC is permanently dead
                _worldState.RecordNpcDefeated(npc.Id);

                if (npc.GoldDrop > 0) { player.Gold += npc.GoldDrop; sb.AppendLine($"You gained {npc.GoldDrop} gold!"); }
                foreach (var lootId in npc.Loot)
                {
                    if (player.Inventory.Count < player.MaxInventory)
                    { player.Inventory.Add(lootId); sb.AppendLine($"You got {GetItemName(lootId)}!"); }
                    else
                    {
                        player.CurrentRoom?.Items.Add(lootId);
                        sb.AppendLine($"{GetItemName(lootId)} fell on the ground (full inventory).");
                        // Track loot that fell on the ground
                        if (player.CurrentRoom != null)
                            _worldState.RecordItemAddedToRoom(player.CurrentRoom.Id, lootId);
                    }
                }
                player.CurrentRoom?.NpcIds.Remove(npc.Id);
                DecrementBuffs(player);

                // Check win condition: demon defeated
                if (npc.Id == "demon")
                {
                    player.IsGameCompleted = true;
                    sb.AppendLine("\n======================================");
                    sb.AppendLine("   CONGRATULATIONS! YOU WON THE GAME!");
                    sb.AppendLine("   You defeated the Castle Demon and");
                    sb.AppendLine("   escaped the castle!");
                    sb.AppendLine("======================================");
                    _save.SaveCompletion(player.Name);
                    result.GameCompleted = true;
                    result.MessageToAll = $"*** {player.Name} completed the game! ***";
                }
            }
            else
            {
                // NPC attacks back
                int pDef = player.GetTotalDefense(_world.Items);
                int dmgToPlayer = Math.Max(1, npc.Attack - pDef + _random.Next(-2, 3));
                player.Hp = Math.Max(0, player.Hp - dmgToPlayer);
                sb.AppendLine($"{npc.Name} attacks back! It dealt {dmgToPlayer} damage.");
                sb.AppendLine($"Your HP: {player.Hp}/{player.MaxHp} | {npc.Name} HP: {npc.Hp}/{npc.MaxHp}");

                if (player.Hp <= 0)
                {
                    player.Hp = player.MaxHp / 2;
                    PlacePlayerInRoom(player);
                    sb.AppendLine("You were defeated! You wake up back in the dungeon cell with half HP...");
                }
                DecrementBuffs(player);
            }

            result.MessageToPlayer = sb.ToString();
            return result;
        }

        // === SHOP / BUY / SELL (M4 - trading) ===
        private CommandResult CmdShop(Player player, string npcName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(npcName))
                return new CommandResult { MessageToPlayer = "Open whose shop? (e.g., 'shop cook')" };
            Npc? npc = FindNpcInRoom(player.CurrentRoom, npcName);
            if (npc == null) return new CommandResult { MessageToPlayer = "That character is not here." };
            if (!npc.IsShopkeeper || npc.ShopId == null || !_world.Shops.ContainsKey(npc.ShopId))
                return new CommandResult { MessageToPlayer = $"{npc.Name} doesn't run a shop." };

            var shop = _world.Shops[npc.ShopId];
            var sb = new StringBuilder();
            sb.AppendLine($"\n=== {shop.Name} ===");
            sb.AppendLine("For sale:");
            foreach (var si in shop.SellItems)
                sb.AppendLine($"  {GetItemName(si.ItemId)} - {si.Price} gold");
            sb.AppendLine($"\nYour gold: {player.Gold}");
            sb.AppendLine("Commands: 'buy <item>' or 'sell <item>'");
            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        private CommandResult CmdBuy(Player player, string itemName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(itemName))
                return new CommandResult { MessageToPlayer = "Buy what?" };
            Npc? shopNpc = null;
            foreach (var id in player.CurrentRoom.NpcIds)
                if (_world.Npcs.ContainsKey(id) && _world.Npcs[id].IsAlive && _world.Npcs[id].IsShopkeeper)
                { shopNpc = _world.Npcs[id]; break; }
            if (shopNpc?.ShopId == null || !_world.Shops.ContainsKey(shopNpc.ShopId))
                return new CommandResult { MessageToPlayer = "There is no shopkeeper here." };

            var shop = _world.Shops[shopNpc.ShopId];
            ShopItem? found = null;
            foreach (var si in shop.SellItems)
            {
                string name = _world.Items.ContainsKey(si.ItemId) ? _world.Items[si.ItemId].Name.ToLower() : si.ItemId;
                if (si.ItemId == itemName || name == itemName) { found = si; break; }
            }
            if (found == null) return new CommandResult { MessageToPlayer = "That item is not for sale here." };
            if (player.Gold < found.Price)
                return new CommandResult { MessageToPlayer = $"Not enough gold. You need {found.Price}, you have {player.Gold}." };
            if (player.Inventory.Count >= player.MaxInventory)
                return new CommandResult { MessageToPlayer = "Your inventory is full!" };

            player.Gold -= found.Price;
            player.Inventory.Add(found.ItemId);
            return new CommandResult { MessageToPlayer = $"You bought {GetItemName(found.ItemId)} for {found.Price} gold. Remaining: {player.Gold} gold." };
        }

        private CommandResult CmdSell(Player player, string itemName)
        {
            if (player.CurrentRoom == null || string.IsNullOrEmpty(itemName))
                return new CommandResult { MessageToPlayer = "Sell what?" };
            Npc? shopNpc = null;
            foreach (var id in player.CurrentRoom.NpcIds)
                if (_world.Npcs.ContainsKey(id) && _world.Npcs[id].IsAlive && _world.Npcs[id].IsShopkeeper)
                { shopNpc = _world.Npcs[id]; break; }
            if (shopNpc?.ShopId == null || !_world.Shops.ContainsKey(shopNpc.ShopId))
                return new CommandResult { MessageToPlayer = "There is no shopkeeper here." };

            string? id2 = FindItemInList(player.Inventory, itemName);
            if (id2 == null) return new CommandResult { MessageToPlayer = "You don't have that item." };
            if (_world.Items.ContainsKey(id2) && _world.Items[id2].Type == "quest")
                return new CommandResult { MessageToPlayer = "You can't sell quest items." };

            var shop = _world.Shops[shopNpc.ShopId];
            int price = _world.Items.ContainsKey(id2) ? Math.Max(1, (int)(_world.Items[id2].Value * shop.BuyMultiplier)) : 1;
            player.Inventory.Remove(id2);
            player.Gold += price;
            return new CommandResult { MessageToPlayer = $"You sold {GetItemName(id2)} for {price} gold. You now have {player.Gold} gold." };
        }

        // === SAY / SHOUT (M1 - player communication) ===
        private CommandResult CmdSay(Player player, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return new CommandResult { MessageToPlayer = "Say what?" };
            return new CommandResult
            {
                MessageToPlayer = $"[Room] You: {message}",
                MessageToRoom = $"[Room] {player.Name}: {message}"
            };
        }

        private CommandResult CmdShout(Player player, string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return new CommandResult { MessageToPlayer = "Shout what?" };
            return new CommandResult
            {
                MessageToPlayer = $"[Shout] You: {message}",
                MessageToAll = $"[Shout] {player.Name}: {message}"
            };
        }

        // === STATUS / STATS ===
        private CommandResult CmdStatus(Player player)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"\n=== {player.Name} ===");
            sb.AppendLine($"HP: {player.Hp}/{player.MaxHp}");
            sb.AppendLine($"Attack: {player.GetTotalAttack(_world.Items)} (base {player.BaseAttack})");
            sb.AppendLine($"Defense: {player.GetTotalDefense(_world.Items)} (base {player.BaseDefense})");
            sb.AppendLine($"Gold: {player.Gold}");
            if (player.AttackBuffTurns > 0) sb.AppendLine($"Attack buff: +{player.AttackBuff} ({player.AttackBuffTurns} turns)");
            sb.AppendLine($"Game completed: {(player.IsGameCompleted ? "Yes" : "No")}");
            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        private CommandResult CmdStats()
        {
            var stats = _save.LoadStats();
            var sb = new StringBuilder();
            sb.AppendLine("\n=== COMPLETION LEADERBOARD ===");
            if (stats.Count == 0) sb.AppendLine("Nobody has completed the game yet.");
            else for (int i = 0; i < stats.Count; i++)
                sb.AppendLine($"  {i + 1}. {stats[i].PlayerName} - {stats[i].CompletedAt}");
            return new CommandResult { MessageToPlayer = sb.ToString() };
        }

        // === QUIT / EXIT / LEAVE ===
        // This command allows the player to gracefully save and disconnect.
        // The DisconnectRequested flag tells the Server to close the connection
        // AFTER sending the farewell message. The actual saving is handled
        // by the Server's finally block (just like a normal disconnect).
        private CommandResult CmdQuit(Player player)
        {
            return new CommandResult
            {
                MessageToPlayer = $"Goodbye, {player.Name}! Your progress has been saved.",
                MessageToRoom = $"{player.Name} left the game.",
                DisconnectRequested = true
            };
        }

        // ===================== HELPER METHODS =====================

        private void DecrementBuffs(Player player)
        {
            if (player.AttackBuffTurns > 0)
            {
                player.AttackBuffTurns--;
                if (player.AttackBuffTurns <= 0) player.AttackBuff = 0;
            }
        }

        private string GetItemName(string itemId)
        {
            return _world.Items.ContainsKey(itemId) ? _world.Items[itemId].Name : itemId;
        }

        /// <summary>Finds an item in a list by ID or by display name.</summary>
        public string? FindItemInList(List<string> items, string name)
        {
            if (items.Contains(name)) return name;
            foreach (var id in items)
                if (_world.Items.ContainsKey(id) && _world.Items[id].Name.ToLower().Contains(name))
                    return id;
            return null;
        }

        /// <summary>Finds an NPC in a room by ID or partial name match.</summary>
        public Npc? FindNpcInRoom(Room room, string name)
        {
            foreach (var npcId in room.NpcIds)
            {
                if (!_world.Npcs.ContainsKey(npcId)) continue;
                var npc = _world.Npcs[npcId];
                if (!npc.IsAlive) continue;
                if (npcId == name || npc.Name.ToLower().Contains(name)) return npc;
            }
            return null;
        }
    }
}
