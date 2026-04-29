using System;
using System.Security.Cryptography;
using System.Text;

namespace PvServer
{
    // =========================================================================
    // AuthService.cs - Handles secure password hashing for player accounts.
    //
    // WHY DO WE HASH PASSWORDS?
    //   Imagine a hacker breaks into our server and steals the save files.
    //   If passwords are stored in plain text like "Password123", the hacker
    //   can read everyone's passwords immediately.
    //
    //   Instead, we use a "hash function" — a one-way mathematical function
    //   that converts a password into a scrambled string of characters.
    //   For example: "Password123" → "a3f5b8c2d1e4..." (64 hex characters)
    //
    //   KEY PROPERTIES OF HASHING:
    //     1. ONE-WAY: You can NOT reverse the hash back to the password.
    //     2. DETERMINISTIC: The same input always produces the same output.
    //     3. UNIQUE: Even a tiny change ("Password124") gives a COMPLETELY
    //        different hash.
    //
    // WHAT IS A "SALT"?
    //   A salt is a random string added to each password BEFORE hashing.
    //   Without a salt, two users with the same password would have the
    //   same hash — a hacker could use a precomputed table ("rainbow table")
    //   to crack them. The salt makes each hash unique, even for identical
    //   passwords.
    //
    //   Example:
    //     User A: "hello" + salt "abc123" → hash "x7y8z9..."
    //     User B: "hello" + salt "def456" → hash "a1b2c3..."  (different!)
    //
    // HOW LOGIN WORKS:
    //   1. Registration: Generate random salt → hash(password + salt) → save both
    //   2. Login: Load saved salt → hash(typed password + saved salt) → compare
    //      If the hashes match, the password is correct!
    // =========================================================================

    public static class AuthService
    {
        /// <summary>
        /// Generates a random 16-byte salt, encoded as a Base64 string.
        /// Each player gets their own unique salt when they register.
        /// </summary>
        public static string GenerateSalt()
        {
            // RandomNumberGenerator is a cryptographically secure random generator.
            // We use 16 bytes (128 bits) which is more than enough for a salt.
            byte[] saltBytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(saltBytes);
            }
            // Convert the raw bytes to a Base64 string for easy storage in JSON.
            return Convert.ToBase64String(saltBytes);
        }

        /// <summary>
        /// Hashes a password with a salt using SHA-256.
        ///
        /// SHA-256 is a widely used hash function that produces a 256-bit (32-byte)
        /// hash, which we represent as a 64-character hexadecimal string.
        /// </summary>
        public static string HashPassword(string password, string salt)
        {
            // Defensive check: never hash a null or empty password
            if (string.IsNullOrEmpty(password)) return "";
            if (string.IsNullOrEmpty(salt)) return "";

            // Step 1: Combine the salt and password into one string.
            //         The salt goes FIRST to prevent certain attack patterns.
            string combined = salt + password;

            // Step 2: Convert the combined string to bytes (SHA-256 works on bytes).
            byte[] inputBytes = Encoding.UTF8.GetBytes(combined);

            // Step 3: Compute the SHA-256 hash.
            byte[] hashBytes = SHA256.HashData(inputBytes);

            // Step 4: Convert the hash bytes to a hexadecimal string.
            //         Example: [0xA3, 0xF5, 0x1B] → "a3f51b"
            var sb = new StringBuilder();
            foreach (byte b in hashBytes)
            {
                sb.Append(b.ToString("x2")); // "x2" means lowercase hex, 2 chars per byte
            }
            return sb.ToString();
        }

        /// <summary>
        /// Verifies if a typed password matches a stored hash.
        /// Returns true if the password is correct, false otherwise.
        /// </summary>
        public static bool VerifyPassword(string typedPassword, string storedHash, string storedSalt)
        {
            if (string.IsNullOrEmpty(typedPassword)) return false;
            if (string.IsNullOrEmpty(storedHash)) return false;
            if (string.IsNullOrEmpty(storedSalt)) return false;

            // Hash the typed password with the same salt that was used during registration.
            string hashOfTyped = HashPassword(typedPassword, storedSalt);

            // Compare the two hashes. If they match, the password is correct!
            // We use OrdinalIgnoreCase because hex strings "a3f5" and "A3F5" are the same.
            return string.Equals(hashOfTyped, storedHash, StringComparison.OrdinalIgnoreCase);
        }
    }
}
