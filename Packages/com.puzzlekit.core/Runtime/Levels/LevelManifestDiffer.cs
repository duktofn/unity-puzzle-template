using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace PuzzleKit.Core
{
    public static class LevelManifestDiffer
    {
        public static List<LevelDescriptor> FindChangedOrAdded(LevelManifest localManifest, LevelManifest remoteManifest)
        {
            List<LevelDescriptor> result = new List<LevelDescriptor>();
            if (remoteManifest?.levels == null || remoteManifest.levels.Count == 0)
            {
                return result;
            }

            Dictionary<string, LevelDescriptor> localById = new Dictionary<string, LevelDescriptor>(StringComparer.Ordinal);
            if (localManifest?.levels != null)
            {
                for (int i = 0; i < localManifest.levels.Count; i++)
                {
                    LevelDescriptor local = localManifest.levels[i];
                    if (local != null && !string.IsNullOrEmpty(local.id))
                    {
                        localById[local.id] = local;
                    }
                }
            }

            for (int i = 0; i < remoteManifest.levels.Count; i++)
            {
                LevelDescriptor remote = remoteManifest.levels[i];
                if (remote == null || string.IsNullOrEmpty(remote.id) || string.IsNullOrEmpty(remote.file))
                {
                    continue;
                }

                if (!localById.TryGetValue(remote.id, out LevelDescriptor local))
                {
                    result.Add(remote);
                    continue;
                }

                bool hashChanged = string.IsNullOrEmpty(remote.hash)
                    || !string.Equals(local.hash, remote.hash, StringComparison.OrdinalIgnoreCase);
                bool fileChanged = !string.Equals(local.file, remote.file, StringComparison.Ordinal);

                if (hashChanged || fileChanged)
                {
                    result.Add(remote);
                }
            }

            return result;
        }

        public static string ComputeHash(string content)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(content ?? string.Empty);
            using SHA256 sha256 = SHA256.Create();
            byte[] hashBytes = sha256.ComputeHash(bytes);
            StringBuilder builder = new StringBuilder(hashBytes.Length * 2);
            for (int i = 0; i < hashBytes.Length; i++)
            {
                builder.Append(hashBytes[i].ToString("x2"));
            }

            return builder.ToString();
        }
    }
}
