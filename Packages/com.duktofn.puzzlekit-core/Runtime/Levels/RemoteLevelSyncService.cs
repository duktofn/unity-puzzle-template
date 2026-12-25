using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class RemoteLevelSyncService
    {
        private const string ManifestFileName = "levels_manifest.json";

        private readonly LevelConfig _config;
        private readonly ILevelHttpClient _httpClient;
        private readonly string _cacheDirectory;
        private readonly string _clientVersion;

        public RemoteLevelSyncService(
            LevelConfig config,
            ILevelHttpClient httpClient,
            string cacheDirectory = null,
            string clientVersion = null)
        {
            _config = config;
            _httpClient = httpClient;
            _cacheDirectory = string.IsNullOrEmpty(cacheDirectory)
                ? Path.Combine(Application.persistentDataPath, "LevelCache")
                : cacheDirectory;
            _clientVersion = string.IsNullOrEmpty(clientVersion) ? Application.version : clientVersion;
        }

        public async UniTask<bool> SyncAsync(CancellationToken ct)
        {
            if (_config == null || string.IsNullOrWhiteSpace(_config.remoteManifestUrl))
            {
                return false;
            }

            try
            {
                string remoteManifestJson = await _httpClient.GetTextAsync(
                    _config.remoteManifestUrl,
                    _config.syncTimeoutSeconds,
                    ct);

                LevelManifest remoteManifest = JsonConvert.DeserializeObject<LevelManifest>(remoteManifestJson);
                if (remoteManifest == null || remoteManifest.levels == null)
                {
                    return false;
                }

                if (!LevelIndexResolver.IsClientVersionCompatible(_clientVersion, remoteManifest.minClientVersion))
                {
                    return false;
                }

                LevelManifest cachedManifest = TryReadCachedManifest();
                List<LevelDescriptor> toDownload = CollectDownloads(cachedManifest, remoteManifest);
                string baseUrl = GetBaseUrl(_config.remoteManifestUrl);

                Directory.CreateDirectory(_cacheDirectory);

                for (int i = 0; i < toDownload.Count; i++)
                {
                    LevelDescriptor descriptor = toDownload[i];
                    if (!TryGetSafeCachePath(descriptor.file, out string targetPath))
                    {
                        return false;
                    }

                    string levelUrl = ResolveLevelUrl(baseUrl, descriptor.file);
                    string levelJson = await _httpClient.GetTextAsync(levelUrl, _config.syncTimeoutSeconds, ct);

                    if (!IsValidJson(levelJson))
                    {
                        return false;
                    }

                    if (!string.IsNullOrEmpty(descriptor.hash))
                    {
                        string computedHash = LevelManifestDiffer.ComputeHash(levelJson);
                        if (!string.Equals(computedHash, descriptor.hash, StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                    }

                    WriteFileAtomic(targetPath, levelJson);
                }

                string manifestPath = Path.Combine(_cacheDirectory, ManifestFileName);
                WriteFileAtomic(manifestPath, remoteManifestJson);
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public LevelManifest TryReadCachedManifest()
        {
            string manifestPath = Path.Combine(_cacheDirectory, ManifestFileName);
            if (!File.Exists(manifestPath))
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(manifestPath);
                LevelManifest manifest = JsonConvert.DeserializeObject<LevelManifest>(json);
                return manifest != null && manifest.levels != null ? manifest : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public string TryReadCachedLevelJson(string file)
        {
            if (!TryGetSafeCachePath(file, out string fullPath) || !File.Exists(fullPath))
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(fullPath);
                return IsValidJson(json) ? json : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private List<LevelDescriptor> CollectDownloads(LevelManifest cachedManifest, LevelManifest remoteManifest)
        {
            List<LevelDescriptor> changed = LevelManifestDiffer.FindChangedOrAdded(cachedManifest, remoteManifest);
            HashSet<string> scheduledIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < changed.Count; i++)
            {
                scheduledIds.Add(changed[i].id);
            }

            for (int i = 0; i < remoteManifest.levels.Count; i++)
            {
                LevelDescriptor descriptor = remoteManifest.levels[i];
                if (descriptor == null
                    || string.IsNullOrEmpty(descriptor.id)
                    || string.IsNullOrEmpty(descriptor.file)
                    || scheduledIds.Contains(descriptor.id))
                {
                    continue;
                }

                if (!TryGetSafeCachePath(descriptor.file, out string cachedPath) || !File.Exists(cachedPath))
                {
                    changed.Add(descriptor);
                    scheduledIds.Add(descriptor.id);
                }
            }

            return changed;
        }

        private bool TryGetSafeCachePath(string relativeFile, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(relativeFile))
            {
                return false;
            }

            string normalizedRoot = Path.GetFullPath(_cacheDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            string combined = Path.GetFullPath(Path.Combine(_cacheDirectory, relativeFile));
            if (!combined.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            fullPath = combined;
            return true;
        }

        private static string GetBaseUrl(string manifestUrl)
        {
            int lastSlash = manifestUrl.LastIndexOf('/');
            return lastSlash >= 0 ? manifestUrl.Substring(0, lastSlash + 1) : string.Empty;
        }

        private static string ResolveLevelUrl(string baseUrl, string file)
        {
            if (file.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || file.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }

            return baseUrl + file.TrimStart('/');
        }

        private static bool IsValidJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                JToken.Parse(json);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static void WriteFileAtomic(string targetPath, string content)
        {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = targetPath + ".tmp";
            File.WriteAllText(tempPath, content);

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, null);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }
    }
}
