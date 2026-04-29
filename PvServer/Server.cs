using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using PvServer.Models;

namespace PvServer
{
    // =========================================================================
    // Server.cs - The TCP network server.
    //
    // This class handles:
    //   1. Accepting new client connections (async)
    //   2. Asking each client for their name (NO password/login!)
    //   3. Reading commands from clients and passing them to GameEngine
    //   4. Sending the results back to the right clients
    //
    // The actual game logic lives in GameEngine. This class is just the
    // "networking glue" that connects players to the engine.
    // =========================================================================

    public class Server
    {
        private readonly Config _config;
        private readonly Logger _logger;
        private readonly PlayerSave _playerSave;
        private readonly WorldStateSave _worldStateSave;
        private readonly WorldData _world;
        private readonly GameEngine _engine;

        // All currently connected players and their network streams
        private readonly List<ConnectedClient> _clients = new List<ConnectedClient>();
        private readonly List<Player> _players = new List<Player>();
        private readonly object _lock = new object();

        /// <summary>
        /// A helper class that links a Player (game data) to their network connection.
        /// </summary>
        private class ConnectedClient
        {
            public Player Player { get; set; }
            public TcpClient TcpClient { get; set; }
            public StreamReader Reader { get; set; }
            public StreamWriter Writer { get; set; }

            public ConnectedClient(Player player, TcpClient tcp)
            {
                Player = player;
                TcpClient = tcp;
                Reader = new StreamReader(tcp.GetStream());
                Writer = new StreamWriter(tcp.GetStream()) { AutoFlush = true };
            }

            public async Task SendAsync(string message)
            {
                try { await Writer.WriteLineAsync(message); }
                catch { /* Client disconnected - ignore */ }
            }
        }

        public Server(Config config)
        {
            _config = config;
            _logger = new Logger(config.LogPath);
            _playerSave = new PlayerSave(config.SavePath);
            _worldStateSave = new WorldStateSave(config.SavePath);

            // Step 1: Load the base world from JSON template files
            _world = GameWorld.LoadAll(config.DataPath);

            // Step 2: Load and apply any saved world state (removed items, dead NPCs, etc.)
            //         This prevents item duplication and NPC respawning after a restart.
            _worldStateSave.Load();
            _worldStateSave.ApplyToWorld(_world);

            // Step 3: Create the game engine with all dependencies
            _engine = new GameEngine(_world, _players, _playerSave, _worldStateSave);
        }

        public async Task StartAsync()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, _config.Port);
            listener.Start();
            await _logger.Info($"MUD Server running on port {_config.Port}...");

            try
            {
                while (true)
                {
                    TcpClient tcp = await listener.AcceptTcpClientAsync();
                    string ep = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
                    await _logger.Info($"New connection from {ep}");
                    // Handle each client in its own async task (non-blocking)
                    _ = Task.Run(() => HandleClientAsync(tcp));
                }
            }
            catch (Exception ex) { await _logger.Error($"Server error: {ex.Message}"); }
            finally { listener.Stop(); }
        }

        private async Task HandleClientAsync(TcpClient tcp)
        {
            ConnectedClient? client = null;
            try
            {
                var player = new Player();
                client = new ConnectedClient(player, tcp);
                string ep = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";

                // --- Simple name prompt (NO authentication) ---
                await client.SendAsync("=== Welcome to Castle Dungeon! ===");
                await client.SendAsync("Enter your name:");

                string? name = await client.Reader.ReadLineAsync();
                if (string.IsNullOrWhiteSpace(name)) name = "Adventurer";
                player.Name = name.Trim();

                // --- DUPLICATE NAME CHECK ---
                // We must prevent two players from connecting with the same name,
                // because the save system and message routing both use the name
                // as a unique identifier. If we allow duplicates, the game state
                // would break (wrong player gets messages, saves overwrite each other).
                //
                // BEST PRACTICE in C#: When comparing strings where case should
                // not matter (e.g., "Hero" == "hero" == "HERO"), use:
                //   string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
                // This is safer and faster than converting both to .ToLower().
                bool nameAlreadyTaken;
                lock (_lock)
                {
                    nameAlreadyTaken = _players.Any(p =>
                        string.Equals(p.Name, player.Name, StringComparison.OrdinalIgnoreCase));
                }

                if (nameAlreadyTaken)
                {
                    await client.SendAsync("This name is already in use. Please reconnect with a different name.");
                    await _logger.Info($"Rejected duplicate name: {player.Name} from {ep}");
                    tcp.Close();
                    return; // Exit this method cleanly — the server keeps running for everyone else
                }

                await _logger.PlayerConnect(player.Name, ep);

                // Try to load saved progress
                var saveData = _playerSave.Load(player.Name);
                if (saveData != null)
                {
                    _playerSave.ApplyToPlayer(player, saveData, _world.Rooms);
                    await client.SendAsync($"Welcome back, {player.Name}! Your progress has been restored.");
                }
                else
                {
                    _engine.PlacePlayerInRoom(player);
                    await client.SendAsync($"Welcome, {player.Name}! You are a new adventurer.");
                }

                // Register the player
                lock (_lock) { _clients.Add(client); _players.Add(player); }

                await client.SendAsync("Type 'help' to see available commands.\n");
                await SendRoomBroadcast(player.CurrentRoom, $"{player.Name} appeared in the room.", player);

                // Show the starting room
                var lookResult = _engine.ProcessCommand(player, "look");
                await client.SendAsync(lookResult.MessageToPlayer);

                // === Main command loop ===
                while (true)
                {
                    string? input = await client.Reader.ReadLineAsync();
                    if (input == null) break; // Client disconnected
                    if (string.IsNullOrWhiteSpace(input)) continue;

                    await _logger.Command(player.Name, input.Trim());

                    // Process the command through the game engine
                    CommandResult result = _engine.ProcessCommand(player, input.Trim());

                    // Send results to the appropriate recipients
                    await DispatchResult(client, result);
                }
            }
            catch (Exception ex) { await _logger.Error($"Client error: {ex.Message}"); }
            finally
            {
                if (client != null)
                {
                    // Save player state AND world state on disconnect
                    if (!string.IsNullOrEmpty(client.Player.Name))
                    {
                        _playerSave.Save(client.Player);
                        _worldStateSave.Save();
                        await _logger.PlayerDisconnect(client.Player.Name);
                    }
                    lock (_lock) { _clients.Remove(client); _players.Remove(client.Player); }
                    if (client.Player.CurrentRoom != null)
                        await SendRoomBroadcast(client.Player.CurrentRoom,
                            $"{client.Player.Name} vanished into the shadows.", client.Player);
                }
                tcp.Close();
            }
        }

        /// <summary>
        /// Sends the CommandResult messages to the right recipients.
        /// </summary>
        private async Task DispatchResult(ConnectedClient sender, CommandResult result)
        {
            // Message to the player who typed the command
            if (!string.IsNullOrEmpty(result.MessageToPlayer))
                await sender.SendAsync(result.MessageToPlayer);

            // Message to old room (when player moved away)
            if (!string.IsNullOrEmpty(result.MessageToOldRoom) && result.OldRoomId != null)
                await SendRoomBroadcastById(result.OldRoomId, result.MessageToOldRoom, sender.Player);

            // Message to current room (e.g., "X arrived", "X picked up sword")
            if (!string.IsNullOrEmpty(result.MessageToRoom) && sender.Player.CurrentRoom != null)
                await SendRoomBroadcast(sender.Player.CurrentRoom, result.MessageToRoom, sender.Player);

            // Message to ALL players (e.g., shout, game completion)
            if (!string.IsNullOrEmpty(result.MessageToAll))
                await SendGlobalBroadcast(result.MessageToAll, sender.Player);
        }

        // --- Broadcast helpers ---

        private async Task SendRoomBroadcast(Room? room, string message, Player? exclude)
        {
            if (room == null) return;
            List<ConnectedClient> targets;
            lock (_lock) { targets = _clients.Where(c => c.Player.CurrentRoom == room && c.Player != exclude).ToList(); }
            foreach (var c in targets) await c.SendAsync(message);
        }

        private async Task SendRoomBroadcastById(string roomId, string message, Player? exclude)
        {
            List<ConnectedClient> targets;
            lock (_lock) { targets = _clients.Where(c => c.Player.CurrentRoomId == roomId && c.Player != exclude).ToList(); }
            foreach (var c in targets) await c.SendAsync(message);
        }

        private async Task SendGlobalBroadcast(string message, Player? exclude)
        {
            List<ConnectedClient> targets;
            lock (_lock) { targets = _clients.Where(c => c.Player != exclude).ToList(); }
            foreach (var c in targets) await c.SendAsync(message);
        }
    }
}
