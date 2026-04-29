using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PvServer
{
    // =========================================================================
    // Logger.cs - Writes log entries to a file with timestamps.
    //
    // WHY? When debugging a server, we need to see what happened and when.
    // Each log entry has a timestamp and severity level (INFO, ERROR, etc.).
    //
    // THREAD SAFETY: We use a SemaphoreSlim to make sure only one thread
    // writes to the file at a time (preventing garbled output).
    // =========================================================================

    public class Logger
    {
        private readonly string _logDirectory;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

        public Logger(string logDirectory)
        {
            _logDirectory = logDirectory;
            if (!Directory.Exists(_logDirectory))
            {
                Directory.CreateDirectory(_logDirectory);
            }
        }

        /// <summary>
        /// Creates the file path for today's log file (one log file per day).
        /// </summary>
        private string GetLogFilePath()
        {
            return Path.Combine(_logDirectory, $"server_{DateTime.Now:yyyy-MM-dd}.log");
        }

        /// <summary>
        /// Writes a log entry with a timestamp, level, and message.
        /// Uses async file I/O so it doesn't block the game server.
        /// </summary>
        public async Task LogAsync(string level, string message)
        {
            string entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}";

            // Also print to the console so we can see it while debugging
            Console.WriteLine(entry);

            // Wait for exclusive access to the file (thread safety)
            await _semaphore.WaitAsync();
            try
            {
                await File.AppendAllTextAsync(GetLogFilePath(), entry + Environment.NewLine);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[LOGGER ERROR] {ex.Message}");
            }
            finally
            {
                // Always release the lock, even if an error occurred
                _semaphore.Release();
            }
        }

        // Convenience methods - makes the calling code cleaner
        public Task Info(string message) => LogAsync("INFO", message);
        public Task Error(string message) => LogAsync("ERROR", message);
        public Task Command(string playerName, string command) =>
            LogAsync("CMD", $"[{playerName}] {command}");
        public Task PlayerConnect(string playerName, string endpoint) =>
            LogAsync("CONNECT", $"{playerName} connected from {endpoint}");
        public Task PlayerDisconnect(string playerName) =>
            LogAsync("DISCONNECT", $"{playerName} disconnected");
    }
}
