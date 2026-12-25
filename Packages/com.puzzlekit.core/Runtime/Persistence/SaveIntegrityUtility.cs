using System;
using System.Security.Cryptography;
using System.Text;

namespace PuzzleKit.Core
{
    public static class SaveIntegrityUtility
    {
        public static string ComputeChecksum(string payload, string key)
        {
            byte[] keyBytes = Encoding.UTF8.GetBytes(key ?? string.Empty);
            byte[] dataBytes = Encoding.UTF8.GetBytes(payload ?? string.Empty);

            using (var hmac = new HMACSHA256(keyBytes))
            {
                byte[] hash = hmac.ComputeHash(dataBytes);
                return BytesToHex(hash);
            }
        }

        public static bool VerifyChecksum(string payload, string key, string expectedChecksum)
        {
            if (string.IsNullOrEmpty(expectedChecksum))
            {
                return false;
            }

            string computed = ComputeChecksum(payload, key);
            if (computed.Length != expectedChecksum.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < computed.Length; i++)
            {
                diff |= computed[i] ^ expectedChecksum[i];
            }

            return diff == 0;
        }

        public static string EncodePayload(string plainJson, string key)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(plainJson ?? string.Empty);
            ApplyXorInPlace(bytes, key);
            return Convert.ToBase64String(bytes);
        }

        public static bool TryDecodePayload(string encoded, string key, out string plainJson)
        {
            if (encoded == null)
            {
                plainJson = null;
                return false;
            }

            try
            {
                byte[] bytes = Convert.FromBase64String(encoded);
                ApplyXorInPlace(bytes, key);
                plainJson = Encoding.UTF8.GetString(bytes);
                return true;
            }
            catch (FormatException)
            {
                plainJson = null;
                return false;
            }
        }

        private static void ApplyXorInPlace(byte[] data, string key)
        {
            if (string.IsNullOrEmpty(key) || data.Length == 0)
            {
                return;
            }

            byte[] keyBytes = Encoding.UTF8.GetBytes(key);
            int keyLength = keyBytes.Length;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)(data[i] ^ keyBytes[i % keyLength]);
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
            {
                builder.Append(bytes[i].ToString("x2"));
            }

            return builder.ToString();
        }
    }
}
