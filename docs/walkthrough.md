# Refactored MUD Game – Walkthrough

## What Changed

### 1. ✅ Everything Translated to English
All class names, variable names, method names, comments, JSON data, and user-facing strings are now in clean English.

### 2. ✅ Authentication Removed
- **Deleted:** `AuthService.cs` (password hashing, login, registration)
- **Before:** Player had to choose login/register, enter username + password
- **After:** Player just enters a name and plays immediately
- Player progress is still saved/loaded by name (just no password)

### 3. ✅ Simplified for High School Students
- **Merged 4 service files** into a single `GameEngine.cs` (combat, trading, commands, dialogs)
- **Removed `Services/` directory** entirely
- **Educational comments** explain *why* code works, not just *what* it does
- **No complex patterns** — straightforward OOP with clear method names

### 4. ✅ Input Validation (Fail-Safe)
- All commands handle null/empty input with friendly messages
- JSON loading uses try/catch with fallback defaults
- NPC/Item lookups check `ContainsKey()` before accessing
- Dialog choices validated with `int.TryParse` and range checking
- Player disconnect never crashes the server

### 5. ✅ Unit Test Ready
**Key design decision:** `GameEngine` contains ALL game logic and returns `CommandResult` objects — it has **zero networking code**.

```csharp
// Example unit test (what a student would write):
var world = GameWorld.LoadAll("Data");
var players = new List<Player>();
var save = new PlayerSave("TestSaves");
var engine = new GameEngine(world, players, save);
var player = new Player { Name = "Tester" };
engine.PlacePlayerInRoom(player);

// Test the "look" command
var result = engine.ProcessCommand(player, "look");
Assert.Contains("Dark Dungeon Cell", result.MessageToPlayer);

// Test movement
var moveResult = engine.ProcessCommand(player, "go north");
Assert.Equal("corridor", player.CurrentRoomId);
Assert.Contains("Stone Corridor", moveResult.MessageToPlayer);
```

### 6. ✅ VS 2022 Compatible
- .NET 8.0 projects (works with .NET 9.0 too)
- Standard `.sln` + `.csproj` structure

---

## File Structure After Refactoring

```
pv/
├── PvGame.sln
├── PvServer/
│   ├── PvServer.csproj
│   ├── Program.cs          ← Entry point
│   ├── Config.cs           ← Loads server_config.json
│   ├── Logger.cs           ← Async file logging
│   ├── Server.cs           ← TCP server (networking only)
│   ├── GameWorld.cs         ← Loads all JSON data files
│   ├── GameEngine.cs        ← ALL game logic (testable!)
│   ├── PlayerSave.cs        ← Save/load player progress
│   ├── Models/
│   │   ├── Player.cs        ← Player data (NO networking)
│   │   ├── Room.cs
│   │   ├── Item.cs
│   │   ├── Npc.cs
│   │   ├── DialogTree.cs
│   │   └── Shop.cs
│   └── Data/
│       ├── server_config.json
│       ├── world.json       ← 12 rooms
│       ├── items.json       ← 13 items
│       ├── npcs.json        ← 9 NPCs
│       ├── dialogs.json     ← 7 dialog trees
│       └── shops.json       ← 2 shops
├── PvClient/
│   ├── PvClient.csproj
│   ├── Program.cs           ← Console client with colors
│   └── client_config.json
└── docs/
    └── navrhovy_dokument.md
```

---

## How to Run in Visual Studio 2022

### Step 1: Open the Solution
1. Open **Visual Studio 2022**
2. Click **File → Open → Project/Solution**
3. Navigate to `C:\Users\hugys\Desktop\pv\`
4. Select **`PvGame.sln`** and click **Open**

### Step 2: Set the Startup Project
1. In **Solution Explorer** (right panel), right-click on **`PvServer`**
2. Choose **"Set as Startup Project"**

### Step 3: Run the Server
1. Press **F5** (or click the green ▶ play button)
2. A console window will open showing: `[INFO] MUD Server running on port 5000...`
3. **Leave this running!**

### Step 4: Run the Client
1. In **Solution Explorer**, right-click on **`PvClient`**
2. Choose **Debug → Start New Instance**
3. A second console window opens — this is your game client
4. Type your name and press Enter to start playing!

### Step 5: Play!
- Type `help` to see all commands
- Type `look` to examine your surroundings
- Type `go north` to move
- Type `talk prisoner` to start a conversation
- Type `take key` to pick up items

### Running Multiple Players
- Right-click `PvClient` → **Debug → Start New Instance** again
- Each instance is a separate player connected to the same server

### Alternative: Run from Command Line
```
# Terminal 1 - Start the server
dotnet run --project PvServer

# Terminal 2 - Start a client
dotnet run --project PvClient
```
