using System;
using System.Security.Cryptography;
using System.Text;

namespace NationalWasteExchange.Helpers
{
    public static class PasswordHasher
    {
        private const string FormatTag = "pbkdf2";
        private const int Iterations = 60000;
        private const int SaltSize = 16;
        private const int KeySize = 32;

        public static string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return string.Empty;
            }

            byte[] salt = new byte[SaltSize];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(salt);
            }

            byte[] key = DeriveKey(password, salt, Iterations);
            return string.Format(
                "{0}${1}${2}${3}",
                FormatTag,
                Iterations,
                Convert.ToBase64String(salt),
                Convert.ToBase64String(key));
        }

        public static bool VerifyPassword(string inputPassword, string storedHash)
        {
            if (string.IsNullOrEmpty(inputPassword) || string.IsNullOrEmpty(storedHash))
            {
                return false;
            }

            if (storedHash.StartsWith(FormatTag + "$", StringComparison.Ordinal))
            {
                return VerifyPbkdf2(inputPassword, storedHash);
            }

            return VerifyLegacySha256(inputPassword, storedHash);
        }

        private static bool VerifyPbkdf2(string inputPassword, string storedHash)
        {
            string[] parts = storedHash.Split('$');
            if (parts.Length != 4)
            {
                return false;
            }

            int iterations;
            byte[] salt;
            byte[] expected;
            try
            {
                iterations = int.Parse(parts[1]);
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            if (iterations <= 0 || iterations > 10000000 || salt.Length == 0 || expected.Length == 0)
            {
                return false;
            }

            byte[] actual = DeriveKey(inputPassword, salt, iterations);
            return FixedTimeEquals(actual, expected);
        }

        private static bool VerifyLegacySha256(string inputPassword, string storedHash)
        {
            string hashOfInput = HashLegacySha256(inputPassword);
            return string.Equals(hashOfInput, storedHash, StringComparison.OrdinalIgnoreCase);
        }

        private static byte[] DeriveKey(string password, byte[] salt, int iterations)
        {
            using (var deriveBytes = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                return deriveBytes.GetBytes(KeySize);
            }
        }

        private static string HashLegacySha256(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return string.Empty;
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                {
                    builder.Append(bytes[i].ToString("x2"));
                }
                return builder.ToString();
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}