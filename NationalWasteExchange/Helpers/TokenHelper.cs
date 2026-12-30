using System;
using System.Security.Cryptography;
using System.Text;

namespace NationalWasteExchange.Helpers
{
    public static class TokenHelper
    {
        /// <summary>Creates a cryptographically random URL-safe token.</summary>
        public static string NewToken(int byteLength = 32)
        {
            byte[] bytes = new byte[byteLength];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            return Convert.ToBase64String(bytes)
                .Replace("+", "-")
                .Replace("/", "_")
                .TrimEnd('=');
        }

        /// <summary>SHA-256 hex hash used to store reset tokens at rest.</summary>
        public static string Hash(string token)
        {
            if (string.IsNullOrEmpty(token)) return "";
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(token));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static string MaskEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email)) return "";
            int at = email.IndexOf('@');
            if (at <= 1) return email;
            string name = email.Substring(0, at);
            string domain = email.Substring(at);
            if (name.Length <= 2) return name.Substring(0, 1) + "***" + domain;
            return name.Substring(0, 1) + new string('*', Math.Min(4, name.Length - 2)) + name.Substring(name.Length - 1) + domain;
        }
    }
}
