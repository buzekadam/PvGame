# Design Document – MUD Text RPG Game (Castle Dungeon)

## Pair Work Division

| Member | Responsibility |
|--------|----------------|
| Member 1 | Server logic (Server.cs, GameEngine.cs), communication protocol, game mechanics (combat, trading), logging, testing |
| Member 2 | Game world (world.json, npcs.json, items.json, dialogs.json), client application, player persistence, documentation |

---

## Architecture Design

```text
┌─────────────────────────────────────────────────────┐
│                    PvServer                          │
│                                                      │
│  Program.cs ──► Config.cs ──► Server.cs              │
│                                    │                 │
│                               GameEngine.cs          │
│                                    │                 │
│              ┌─────────────────────┼──────────┐      │
│              │                     │          │      │
│          GameWorld.cs         PlayerSave.cs   │      │
│          (data loading)       (persistence)   │      │
│              │                     │          │      │
│              ▼                     ▼          ▼      │
│     ┌────────────────┐    ┌──────────┐               │
│     │ Data/ (JSON)   │    │ Saves/   │               │
│     │ world.json     │    │ hrdina.json│             │
│     │ npcs.json      │    │ stats.json│              │
│     │ items.json     │    └──────────┘               │
│     │ dialogs.json   │                               │
│     │ shops.json     │         Logger.cs ──► Logs/    │
│     └────────────────┘                               │
└─────────────────────────────────────────────────────┘

┌─────────────────────────────┐
│         PvClient            │
│  Program.cs                 │
│  - TCP connection to server │
│  - Receiving messages       │
│  - Sending commands         │
│  - Colored output           │
│  client_config.json         │
└─────────────────────────────┘
```

### Models (PvServer/Models/)

| Class | Description |
|-------|-------------|
| `Room` | Room with Id, Name, Description, Exits, Items, NpcIds, IsLocked, LockCondition |
| `Player` | Player with HP, Attack, Defense, Gold, Inventory (No auth data) |
| `Item` | Item with Type (weapon/armor/consumable/quest/key/misc), Value, Effect |
| `Npc` | NPC with combat stats, DialogId, ShopId, Loot |
| `DialogTree` | Tree-based dialog with nodes and options |
| `Shop` | Shop with inventory and buy-back multiplier |

---

## Client-Server Communication

### Protocol
- **Transport:** TCP (raw socket)
- **Message Format:** Text lines terminated by `\r\n` (telnet-compatible)
- **Encoding:** UTF-8
- **Direction:** Full-duplex – both server and client can send messages at any time

### Communication Phases

#### 1. Login
```text
Server → "=== Welcome to Castle Dungeon! ==="
Server → "Enter your name:"
Client → "TestHero"
Server → "Welcome, TestHero! You are a new adventurer."
```

#### 2. Game Commands
```text
Client → "go north"
Server → "--- Stone Corridor ---"
Server → "A long stone corridor..."
Server → "Exits: south, east, north"
Server → "NPCs here: Drunk Guard"

Client → "talk guard"
Server → "The drunk guard mumbles: '*hic* Who goes there?'"
Server → "  1) Which way is out?"
Server → "  2) Never mind."
Server → "Enter your choice:"
Client → "1"
Server → "North is the guard tower, watch out for goblins..."

Client → "attack goblin"
Server → "You attacked Goblin Scout! You dealt 12 damage."
Server → "Goblin Scout attacks back! It dealt 5 damage."
Server → "Your HP: 45/50 | Goblin Scout HP: 18/30"
```

#### 3. Multi-player Communication
```text
Client A → "say Hello everyone!"
Server → Client A: "[Room] You: Hello everyone!"
Server → Client B: "[Room] TestHero: Hello everyone!"

Client A → "shout Who is online?"
Server → all: "[Shout] TestHero: Who is online?"
```

---

## Game World Outline

### Theme
Escape from a crumbling castle besieged by an enemy army and demons. The player wakes up in a dungeon and must find a way out.

### Map (12 rooms)

```text
                    North Tower
                        |
Dark Dungeon ── Corridor ── Guard Tower ── Ramparts
                  |
               Armory ── Kitchen ── Great Hall ── Courtyard ── Main Gate [BOSS]
                                          |
                                     Library [🔒] ── Alchemy Lab
```

### NPC Characters (9)

| NPC | Room | Type | Function |
|-----|------|------|----------|
| Dying Prisoner | Dungeon | Dialog | Story hints |
| Drunk Guard | Corridor | Dialog | Castle information |
| Goblin Scout | Guard Tower | Enemy | HP 30, Attack 8 |
| Orc Warrior | Ramparts | Enemy | HP 45, Attack 12 |
| Martha the Cook | Kitchen | Shopkeeper | Sells food and potions |
| Knight Aldric | Great Hall | Dialog | Quest hints |
| Librarian Erasmus | Library | Dialog | Info on artifacts |
| Alchemist Zoran | Alchemy Lab | Shopkeeper | Sells potions |
| Castle Demon | Main Gate | Boss | HP 80, Attack 18 |

### Items (13)

| Item | Type | Effect |
|------|------|--------|
| Old Key | key | Unlocks library |
| Steel Sword | weapon | +10 attack |
| Wooden Shield | armor | +5 defense |
| Health Potion | consumable | +30 HP |
| Strength Potion | consumable | +5 attack for 3 turns |
| Royal Seal | quest | Artifact for the gate |
| Magic Crystal | quest | Artifact for the gate |
| Scroll of Strength | consumable | Permanent +3 attack |
| ... and others | | |

---

## Game Objective (P1)

1. Find the **Royal Seal** (Great Hall)
2. Find the **Magic Crystal** (North Tower)
3. Unlock the **Main Gate** (both artifacts)
4. Defeat the **Castle Demon** at the gate
5. → **GAME COMPLETED** → saved to leaderboard

---

## Chosen Game Mechanics

| # | Mechanic | Justification |
|---|----------|---------------|
| M1 | Player communication | `say` (room), `shout` (global), join/leave notifications |
| M2 | NPC combat | Turn-based combat, loot, stats – core RPG mechanic |
| M4 | Trading | Economy (gold), shopkeepers in kitchen and alchemy lab |
| M5 | Branching dialogs | Tree-based dialogs from files with player choices |
| M11 | Locked rooms | Library (key), Main Gate (2 artifacts) |

---

## External Files Format

All game data is in **JSON** format:

| File | Content |
|------|---------|
| `world.json` | Rooms, exits, connections, locks |
| `npcs.json` | NPCs with combat stats, loot, dialog/shop references |
| `items.json` | Items with types, values, effects |
| `dialogs.json` | Tree-based dialogs (nodes + options) |
| `shops.json` | Shop inventories |
| `server_config.json` | Port, paths, server settings |
| `client_config.json` | IP, port for the client |

### Config vs. Resources vs. External Files

- **Config:** `server_config.json`, `client_config.json` – application settings
- **Game Data (external):** `world.json`, `npcs.json`, `items.json`, `dialogs.json`, `shops.json` – game content modifiable without recompilation
- **User Data:** `Saves/*.json` (saved games), `Logs/*.log` (logs)
