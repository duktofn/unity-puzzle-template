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
        private LevelManifest _cachedManifest;
        private bool _isSyncing;

        internal string ClientVersion => _clientVersion;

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
            if (_isSyncing || _config == null || string.IsNullOrWhiteSpace(_config.remoteManifestUrl))
            {
                return false;
            }

            _isSyncing = true;
            List<(string stagePath, string targetPath)> stagedFiles = new List<(string, string)>();
            List<(string targetPath, string backupPath, bool existedBefore)> committedTargets =
                new List<(string, string, bool)>();
            bool manifestCommitted = false;
            try
            {
                string remoteManifestJson = await _httpClient.GetTextAsync(
                    _config.remoteManifestUrl,
                    _config.syncTimeoutSeconds,
                    ct);

                LevelManifest remoteManifest = JsonConvert.DeserializeObject<LevelManifest>(remoteManifestJson);
                if (remoteManifest == null || remoteManifest.levels == null || remoteManifest.levels.Count == 0)
                {
                    return false;
                }

                if (!LevelIndexResolver.IsClientVersionCompatible(_clientVersion, remoteManifest.minClientVersion))
                {
                    return false;
                }

                if (!ValidateManifestPathsAndHashes(remoteManifest))
                {
                    return false;
                }

                LevelManifest cachedManifest = TryReadCachedManifest();
                List<LevelDescriptor> toDownload = CollectDownloads(cachedManifest, remoteManifest);
                string baseUrl = GetBaseUrl(_config.remoteManifestUrl);

                Directory.CreateDirectory(_cacheDirectory);

                Dictionary<string, string> stagedHashByTarget = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < toDownload.Count; i++)
                {
                    LevelDescriptor descriptor = toDownload[i];
                    if (!TryGetSafeCachePath(descriptor.file, out string targetPath))
                    {
                        return false;
                    }

                    if (stagedHashByTarget.TryGetValue(targetPath, out string stagedHash))
                    {
                        if (!string.IsNullOrEmpty(descriptor.hash)
                            && !string.Equals(stagedHash, descriptor.hash, StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }

                        continue;
                    }

                    string levelUrl = ResolveLevelUrl(baseUrl, descriptor.file);
                    string levelJson = await _httpClient.GetTextAsync(levelUrl, _config.syncTimeoutSeconds, ct);

                    if (!IsValidJson(levelJson))
                    {
                        return false;
                    }

                    string computedHash = LevelManifestDiffer.ComputeHash(levelJson);
                    if (!string.IsNullOrEmpty(descriptor.hash)
                        && !string.Equals(computedHash, descriptor.hash, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    string stagePath = targetPath + ".stage";
                    stagedFiles.Add((stagePath, targetPath));
                    stagedHashByTarget[targetPath] = computedHash;
                    WriteStageFile(stagePath, levelJson);
                }

                for (int i = 0; i < stagedFiles.Count; i++)
                {
                    string stagePath = stagedFiles[i].stagePath;
                    string targetPath = stagedFiles[i].targetPath;
                    if (File.Exists(targetPath))
                    {
                        string backupPath = targetPath + ".bak";
                        File.Replace(stagePath, targetPath, backupPath);
                        committedTargets.Add((targetPath, backupPath, true));
                    }
                    else
                    {
                        File.Move(stagePath, targetPath);
                        committedTargets.Add((targetPath, null, false));
                    }
                }

                string manifestPath = Path.Combine(_cacheDirectory, ManifestFileName);
                WriteFileAtomic(manifestPath, remoteManifestJson);
                manifestCommitted = true;
                _cachedManifest = remoteManifest;
                return true;
            }
            catch (Exception)
            {
                if (!manifestCommitted)
                {
                    RollbackCommittedTargets(committedTargets);
                }

                return false;
            }
            finally
            {
                CleanupStageFiles(stagedFiles);
                CleanupBackupFiles(committedTargets);
                _isSyncing = false;
            }
        }

        public LevelManifest TryReadCachedManifest()
        {
            string manifestPath = Path.Combine(_cacheDirectory, ManifestFileName);
            if (!File.Exists(manifestPath))
            {
                _cachedManifest = null;
                return null;
            }

            if (_cachedManifest != null)
            {
                return _cachedManifest;
            }

            try
            {
                string json = File.ReadAllText(manifestPath);
                LevelManifest manifest = JsonConvert.DeserializeObject<LevelManifest>(json);
                if (manifest != null && manifest.levels != null && manifest.levels.Count > 0)
                {
                    _cachedManifest = manifest;
                    return _cachedManifest;
                }

                return null;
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
            if (string.IsNullOrWhiteSpace(relativeFile) || relativeFile.Contains("://"))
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

            string manifestFullPath = Path.GetFullPath(Path.Combine(_cacheDirectory, ManifestFileName));
            if (string.Equals(combined, manifestFullPath, StringComparison.OrdinalIgnoreCase))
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
            return baseUrl + file.Replace('\\', '/').TrimStart('/');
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

        private static void WriteStageFile(string stagePath, string content)
        {
            string directory = Path.GetDirectoryName(stagePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(stagePath, content);
        }

        private static void MoveAtomic(string sourcePath, string targetPath)
        {
            if (File.Exists(targetPath))
            {
                File.Replace(sourcePath, targetPath, null);
            }
            else
            {
                File.Move(sourcePath, targetPath);
            }
        }

        private static void WriteFileAtomic(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            WriteStageFile(tempPath, content);
            MoveAtomic(tempPath, targetPath);
        }

        private bool ValidateManifestPathsAndHashes(LevelManifest manifest)
        {
            Dictionary<string, string> hashByTarget = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < manifest.levels.Count; i++)
            {
                LevelDescriptor descriptor = manifest.levels[i];
                if (descriptor == null || string.IsNullOrEmpty(descriptor.file))
                {
                    continue;
                }

                if (!TryGetSafeCachePath(descriptor.file, out string targetPath))
                {
                    return false;
                }

                if (hashByTarget.TryGetValue(targetPath, out string existingHash))
                {
                    if (!string.IsNullOrEmpty(existingHash)
                        && !string.IsNullOrEmpty(descriptor.hash)
                        && !string.Equals(existingHash, descriptor.hash, StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    if (string.IsNullOrEmpty(existingHash) && !string.IsNullOrEmpty(descriptor.hash))
                    {
                        hashByTarget[targetPath] = descriptor.hash;
                    }
                }
                else
                {
                    hashByTarget[targetPath] = descriptor.hash;
                }
            }

            return true;
        }

        private static void RollbackCommittedTargets(List<(string targetPath, string backupPath, bool existedBefore)> committedTargets)
        {
            for (int i = committedTargets.Count - 1; i >= 0; i--)
            {
                var entry = committedTargets[i];
                try
                {
                    if (entry.existedBefore)
                    {
                        if (!string.IsNullOrEmpty(entry.backupPath) && File.Exists(entry.backupPath))
                        {
                            MoveAtomic(entry.backupPath, entry.targetPath);
                        }
                    }
                    else if (File.Exists(entry.targetPath))
                    {
                        File.Delete(entry.targetPath);
                    }
                }
                catch (Exception)
                {
                }
            }
        }

        private static void CleanupBackupFiles(List<(string targetPath, string backupPath, bool existedBefore)> committedTargets)
        {
            for (int i = 0; i < committedTargets.Count; i++)
            {
                string backupPath = committedTargets[i].backupPath;
                if (!string.IsNullOrEmpty(backupPath) && File.Exists(backupPath))
                {
                    try
                    {
                        File.Delete(backupPath);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static void CleanupStageFiles(List<(string stagePath, string targetPath)> stagedFiles)
        {
            for (int i = 0; i < stagedFiles.Count; i++)
            {
                string stagePath = stagedFiles[i].stagePath;
                if (File.Exists(stagePath))
                {
                    try
                    {
                        File.Delete(stagePath);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }
}
