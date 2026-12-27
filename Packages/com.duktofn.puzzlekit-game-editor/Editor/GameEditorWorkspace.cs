using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using PuzzleKit.Core;
using UnityEditor;
using UnityEngine;

namespace PuzzleKit.GameEditor
{
    public sealed class GameEditorWorkspace
    {
        public const string DefaultWorkspaceAssetPath = "Assets/Starter/Levels";

        private readonly HashSet<string> _pendingDeletions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<LevelDocument, string> _persistedIds = new Dictionary<LevelDocument, string>();

        public string WorkspaceAssetPath { get; private set; } = DefaultWorkspaceAssetPath;
        public LevelManifest Manifest { get; private set; } = new LevelManifest();
        public List<LevelDocument> Documents { get; } = new List<LevelDocument>();
        public RemoteConfigData RemoteConfig { get; private set; } = new RemoteConfigData();

        public static bool IsValidAssetsRelativePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = path.Replace('\\', '/').Trim().TrimEnd('/');
            if (normalized.Contains(".."))
            {
                return false;
            }

            if (normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "Packages", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(normalized, "Assets", StringComparison.Ordinal))
            {
                return true;
            }

            if (!normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return false;
            }

            string relative = normalized.Substring("Assets/".Length);
            return relative.Length > 0
                && relative[0] != '/'
                && !Path.IsPathRooted(relative)
                && relative.IndexOf(':') < 0;
        }

        public static bool IsValidLevelId(string levelId)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return false;
            }

            for (int i = 0; i < levelId.Length; i++)
            {
                char ch = levelId[i];
                bool isAsciiLetter = (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z');
                bool isDigit = ch >= '0' && ch <= '9';
                if (!isAsciiLetter && !isDigit && ch != '_' && ch != '-')
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsPathInsideDirectory(string candidatePath, string rootDirectory)
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(rootDirectory))
            {
                return false;
            }

            string trimmedCandidate = candidatePath.TrimEnd();
            char trimmedLast = trimmedCandidate[trimmedCandidate.Length - 1];
            if (trimmedLast == Path.DirectorySeparatorChar || trimmedLast == Path.AltDirectorySeparatorChar)
            {
                return false;
            }

            string fullCandidate = Path.GetFullPath(trimmedCandidate);
            char lastChar = fullCandidate[fullCandidate.Length - 1];
            if (lastChar == Path.DirectorySeparatorChar || lastChar == Path.AltDirectorySeparatorChar)
            {
                return false;
            }

            string normalizedRoot = NormalizeDirectoryPath(rootDirectory);
            return fullCandidate.Length > normalizedRoot.Length
                && fullCandidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsInsidePackagesDirectory(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
            {
                return false;
            }

            string normalizedTarget = NormalizeDirectoryPath(fullPath);
            string[] packageRoots =
            {
                NormalizeDirectoryPath(Path.Combine(Application.dataPath, "..", "Packages")),
                NormalizeDirectoryPath(Path.Combine(Application.dataPath, "..", "..", "Packages"))
            };

            for (int i = 0; i < packageRoots.Length; i++)
            {
                if (normalizedTarget.StartsWith(packageRoots[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public void SetWorkspacePath(string assetsRelativePath)
        {
            string normalized = (assetsRelativePath ?? string.Empty).Replace('\\', '/').Trim().TrimEnd('/');
            if (!IsValidAssetsRelativePath(normalized))
            {
                throw new ArgumentException($"Workspace path must stay under 'Assets/': '{assetsRelativePath}'.");
            }

            WorkspaceAssetPath = normalized;
        }

        public void Load()
        {
            try
            {
                string workspaceFullPath = ResolveWorkspaceFullPath();

                string manifestPath = Path.Combine(workspaceFullPath, "levels_manifest.json");
                LevelManifest loadedManifest = File.Exists(manifestPath)
                    ? JsonConvert.DeserializeObject<LevelManifest>(File.ReadAllText(manifestPath)) ?? new LevelManifest()
                    : new LevelManifest();

                if (loadedManifest.levels == null)
                {
                    loadedManifest.levels = new List<LevelDescriptor>();
                }

                HashSet<string> usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < loadedManifest.levels.Count; i++)
                {
                    LevelDescriptor existing = loadedManifest.levels[i];
                    if (existing != null && !string.IsNullOrWhiteSpace(existing.id))
                    {
                        usedIds.Add(existing.id);
                    }
                }

                List<LevelDocument> loadedDocuments = new List<LevelDocument>(loadedManifest.levels.Count);
                Dictionary<LevelDocument, string> loadedPersistedIds = new Dictionary<LevelDocument, string>(loadedManifest.levels.Count);

                for (int i = 0; i < loadedManifest.levels.Count; i++)
                {
                    LevelDescriptor descriptor = loadedManifest.levels[i];
                    if (descriptor == null)
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(descriptor.id))
                    {
                        descriptor.id = GenerateUniqueLevelId(usedIds, loadedDocuments.Count);
                        usedIds.Add(descriptor.id);
                    }
                    else if (!IsValidLevelId(descriptor.id))
                    {
                        throw new InvalidOperationException($"Invalid level ID '{descriptor.id}' in levels_manifest.json.");
                    }

                    if (string.IsNullOrEmpty(descriptor.file))
                    {
                        descriptor.file = $"levels/{descriptor.id}.json";
                    }

                    string levelFullPath = Path.GetFullPath(Path.Combine(workspaceFullPath, descriptor.file.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar)));
                    if (!IsPathInsideDirectory(levelFullPath, workspaceFullPath))
                    {
                        throw new InvalidOperationException($"Level file path escapes workspace: '{descriptor.file}'.");
                    }

                    string payload = File.Exists(levelFullPath) ? File.ReadAllText(levelFullPath) : "{}";
                    LevelDocument doc = new LevelDocument
                    {
                        Descriptor = descriptor,
                        PayloadJson = payload,
                        FilePath = levelFullPath,
                        IsDirty = false
                    };

                    loadedDocuments.Add(doc);
                    loadedPersistedIds[doc] = descriptor.id;
                }

                RemoteConfigData loadedRemoteConfig = ReadRemoteConfig(workspaceFullPath);

                Documents.Clear();
                _pendingDeletions.Clear();
                _persistedIds.Clear();
                loadedManifest.levels.RemoveAll(d => d == null);
                Manifest = loadedManifest;
                Documents.AddRange(loadedDocuments);
                foreach (KeyValuePair<LevelDocument, string> pair in loadedPersistedIds)
                {
                    _persistedIds[pair.Key] = pair.Value;
                }

                RemoteConfig = loadedRemoteConfig;
                ReindexLevels();
            }
            catch
            {
                ResetState();
                throw;
            }
        }

        public void ReloadRemoteConfig()
        {
            RemoteConfig = ReadRemoteConfig(ResolveWorkspaceFullPath());
        }

        public void SaveAll()
        {
            if (!IsValidAssetsRelativePath(WorkspaceAssetPath))
            {
                throw new InvalidOperationException($"Refusing to save outside 'Assets/': '{WorkspaceAssetPath}'.");
            }

            string workspaceFullPath = ResolveWorkspaceFullPath();
            HashSet<string> usedIds = CollectCurrentIds();
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> resolvedRelativeFiles = new List<string>(Documents.Count);
            List<string> resolvedFullPaths = new List<string>(Documents.Count);
            List<string> orphanedPaths = new List<string>();

            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                if (string.IsNullOrWhiteSpace(descriptor.id))
                {
                    descriptor.id = GenerateUniqueLevelId(usedIds);
                    usedIds.Add(descriptor.id);
                }

                if (!IsValidLevelId(descriptor.id))
                {
                    throw new InvalidOperationException($"Invalid level ID '{descriptor.id}'. Only letters, digits, '_' and '-' are allowed.");
                }

                if (!seenIds.Add(descriptor.id))
                {
                    throw new InvalidOperationException($"Duplicate level ID '{descriptor.id}'.");
                }

                string relativeFile = ResolveRelativeFileForSave(doc);
                string levelFullPath = Path.GetFullPath(Path.Combine(workspaceFullPath, relativeFile.Replace('/', Path.DirectorySeparatorChar)));
                if (!IsPathInsideDirectory(levelFullPath, workspaceFullPath))
                {
                    throw new InvalidOperationException($"Level file path escapes workspace: '{relativeFile}'.");
                }

                if (!seenFullPaths.Add(levelFullPath))
                {
                    throw new InvalidOperationException($"Duplicate target level file path '{relativeFile}'.");
                }

                if (!string.IsNullOrEmpty(doc.FilePath)
                    && IsPathInsideDirectory(doc.FilePath, workspaceFullPath)
                    && !string.Equals(Path.GetFullPath(doc.FilePath), levelFullPath, StringComparison.OrdinalIgnoreCase))
                {
                    orphanedPaths.Add(Path.GetFullPath(doc.FilePath));
                }

                resolvedRelativeFiles.Add(relativeFile);
                resolvedFullPaths.Add(levelFullPath);
            }

            Directory.CreateDirectory(workspaceFullPath);
            ReindexLevels();
            Manifest.levels.Clear();

            HashSet<string> writtenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                string payload = NormalizePayloadJson(doc.PayloadJson);
                string relativeFile = resolvedRelativeFiles[i];
                string levelFullPath = resolvedFullPaths[i];

                descriptor.index = i;
                descriptor.file = relativeFile;
                descriptor.hash = LevelManifestDiffer.ComputeHash(payload);

                string levelDir = Path.GetDirectoryName(levelFullPath);
                if (!string.IsNullOrEmpty(levelDir))
                {
                    Directory.CreateDirectory(levelDir);
                }

                File.WriteAllText(levelFullPath, payload);
                writtenPaths.Add(levelFullPath);
                doc.PayloadJson = payload;
                doc.FilePath = levelFullPath;
                doc.IsDirty = false;
                _persistedIds[doc] = descriptor.id;
                Manifest.levels.Add(descriptor);
            }

            for (int i = 0; i < orphanedPaths.Count; i++)
            {
                _pendingDeletions.Add(orphanedPaths[i]);
            }

            foreach (string pendingPath in _pendingDeletions)
            {
                if (!writtenPaths.Contains(pendingPath) && IsPathInsideDirectory(pendingPath, workspaceFullPath))
                {
                    DeleteWorkspaceFile(pendingPath);
                }
            }

            _pendingDeletions.Clear();

            Manifest.updatedUtc = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(workspaceFullPath, "levels_manifest.json"), JsonConvert.SerializeObject(Manifest, Formatting.Indented));
            File.WriteAllText(Path.Combine(workspaceFullPath, "remote_config.json"), SerializeRemoteConfigJson());
            AssetDatabase.Refresh();
        }

        public LevelDocument AddLevel(string payloadJson)
        {
            string id = GenerateUniqueLevelId();
            string payload = NormalizePayloadJson(payloadJson);
            LevelDescriptor descriptor = new LevelDescriptor
            {
                id = id,
                index = Documents.Count,
                difficulty = 1,
                file = $"levels/{id}.json",
                hash = LevelManifestDiffer.ComputeHash(payload)
            };

            LevelDocument doc = new LevelDocument
            {
                Descriptor = descriptor,
                PayloadJson = payload,
                FilePath = Path.GetFullPath(Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar))),
                IsDirty = true
            };

            Manifest.levels.Add(descriptor);
            Documents.Add(doc);
            _persistedIds[doc] = descriptor.id;
            ReindexLevels();
            return doc;
        }

        public LevelDocument DuplicateLevel(int index)
        {
            if (index < 0 || index >= Documents.Count)
            {
                return null;
            }

            LevelDocument source = Documents[index];
            string id = GenerateUniqueLevelId();
            string payload = NormalizePayloadJson(source.PayloadJson);

            LevelDescriptor descriptor = new LevelDescriptor
            {
                id = id,
                index = index + 1,
                difficulty = source.Descriptor.difficulty,
                file = $"levels/{id}.json",
                hash = LevelManifestDiffer.ComputeHash(payload)
            };

            LevelDocument clone = new LevelDocument
            {
                Descriptor = descriptor,
                PayloadJson = payload,
                FilePath = Path.GetFullPath(Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar))),
                IsDirty = true
            };

            int insertIndex = index + 1;
            Manifest.levels.Insert(insertIndex, descriptor);
            Documents.Insert(insertIndex, clone);
            _persistedIds[clone] = descriptor.id;
            ReindexLevels();
            return clone;
        }

        public void DeleteLevel(int index)
        {
            if (index < 0 || index >= Documents.Count)
            {
                return;
            }

            LevelDocument doc = Documents[index];
            string workspaceFullPath = ResolveWorkspaceFullPath();
            if (!string.IsNullOrEmpty(doc.FilePath) && IsPathInsideDirectory(doc.FilePath, workspaceFullPath))
            {
                _pendingDeletions.Add(Path.GetFullPath(doc.FilePath));
            }

            _persistedIds.Remove(doc);
            Documents.RemoveAt(index);
            if (index < Manifest.levels.Count)
            {
                Manifest.levels.RemoveAt(index);
            }

            ReindexLevels();
        }

        public void MoveLevel(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= Documents.Count || toIndex < 0 || toIndex >= Documents.Count || fromIndex == toIndex)
            {
                return;
            }

            LevelDocument doc = Documents[fromIndex];
            Documents.RemoveAt(fromIndex);
            Documents.Insert(toIndex, doc);

            Manifest.levels.Clear();
            for (int i = 0; i < Documents.Count; i++)
            {
                Documents[i].Descriptor.index = i;
                Manifest.levels.Add(Documents[i].Descriptor);
            }
        }

        public PublishBundle BuildPublishBundle()
        {
            string workspaceFullPath = ResolveWorkspaceFullPath();
            string publishedLevelsRoot = Path.GetFullPath(Path.Combine(workspaceFullPath, "levels"));
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> publishedRelativeFiles = new List<string>(Documents.Count);

            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                if (!IsValidLevelId(descriptor.id))
                {
                    throw new InvalidOperationException($"Invalid level ID '{descriptor.id}'. Only letters, digits, '_' and '-' are allowed.");
                }

                if (!seenIds.Add(descriptor.id))
                {
                    throw new InvalidOperationException($"Duplicate level ID '{descriptor.id}'.");
                }

                string relativeFile = ResolveRelativeFileForSave(doc);
                string levelFullPath = Path.GetFullPath(Path.Combine(workspaceFullPath, relativeFile.Replace('/', Path.DirectorySeparatorChar)));
                if (!IsPathInsideDirectory(levelFullPath, workspaceFullPath))
                {
                    throw new InvalidOperationException($"Level file path escapes workspace: '{relativeFile}'.");
                }

                string publishedRelativeFile = NormalizePublishedRelativeFile(relativeFile);
                string publishedFullPath = Path.GetFullPath(Path.Combine(workspaceFullPath, publishedRelativeFile.Replace('/', Path.DirectorySeparatorChar)));
                if (!IsPathInsideDirectory(publishedFullPath, publishedLevelsRoot))
                {
                    throw new InvalidOperationException($"Level file path escapes levels directory: '{relativeFile}'.");
                }

                if (!seenFullPaths.Add(publishedFullPath))
                {
                    throw new InvalidOperationException($"Duplicate target level file path '{publishedRelativeFile}'.");
                }

                publishedRelativeFiles.Add(publishedRelativeFile);
            }

            LevelManifest publishedManifest = new LevelManifest
            {
                schemaVersion = Manifest.schemaVersion,
                minClientVersion = Manifest.minClientVersion,
                contentVersion = Manifest.contentVersion,
                updatedUtc = DateTime.UtcNow.ToString("O"),
                endOfLevelsMode = Manifest.endOfLevelsMode,
                loopFromIndex = Manifest.loopFromIndex,
                levels = new List<LevelDescriptor>(Documents.Count)
            };

            Dictionary<string, string> levelFiles = new Dictionary<string, string>(StringComparer.Ordinal);

            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                string payload = NormalizePayloadJson(doc.PayloadJson);
                string publishedRelativeFile = publishedRelativeFiles[i];

                publishedManifest.levels.Add(new LevelDescriptor
                {
                    id = descriptor.id,
                    index = i,
                    difficulty = descriptor.difficulty,
                    file = publishedRelativeFile,
                    hash = LevelManifestDiffer.ComputeHash(payload)
                });
                levelFiles[publishedRelativeFile] = payload;
            }

            return new PublishBundle
            {
                ManifestJson = JsonConvert.SerializeObject(publishedManifest, Formatting.Indented),
                RemoteConfigJson = SerializeRemoteConfigJson(),
                LevelFiles = levelFiles
            };
        }

        public int BulkExportJson(string targetDirectory)
        {
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                return 0;
            }

            string fullTarget = Path.GetFullPath(targetDirectory);
            if (IsInsidePackagesDirectory(fullTarget))
            {
                throw new InvalidOperationException("Bulk export target must not be inside Packages/.");
            }

            List<string> destinationPaths = new List<string>(Documents.Count);
            HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                string id = doc.Descriptor.id;
                if (!IsValidLevelId(id))
                {
                    throw new InvalidOperationException($"Invalid level ID '{id}'. Only letters, digits, '_' and '-' are allowed.");
                }

                string filePath = Path.GetFullPath(Path.Combine(fullTarget, $"{id}.json"));
                if (!IsPathInsideDirectory(filePath, fullTarget))
                {
                    throw new InvalidOperationException($"Export path escapes target directory: '{id}'.");
                }

                if (!seenPaths.Add(filePath))
                {
                    throw new InvalidOperationException($"Duplicate export file path '{id}.json'.");
                }

                destinationPaths.Add(filePath);
            }

            Directory.CreateDirectory(fullTarget);
            for (int i = 0; i < Documents.Count; i++)
            {
                File.WriteAllText(destinationPaths[i], NormalizePayloadJson(Documents[i].PayloadJson));
            }

            return Documents.Count;
        }

        public int BulkImportJson(string sourceDirectory)
        {
            if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
            {
                return 0;
            }

            string[] files = Directory.GetFiles(sourceDirectory, "*.json", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            Dictionary<string, LevelDocument> byId = new Dictionary<string, LevelDocument>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Documents.Count; i++)
            {
                if (!string.IsNullOrEmpty(Documents[i].Descriptor.id))
                {
                    byId[Documents[i].Descriptor.id] = Documents[i];
                }
            }

            int imported = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string fileName = Path.GetFileName(files[i]);
                if (string.Equals(fileName, "levels_manifest.json", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "remote_config.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string id = Path.GetFileNameWithoutExtension(fileName);
                if (!IsValidLevelId(id))
                {
                    continue;
                }

                string payload = NormalizePayloadJson(File.ReadAllText(files[i]));
                if (byId.TryGetValue(id, out LevelDocument existing))
                {
                    existing.PayloadJson = payload;
                    existing.Descriptor.hash = LevelManifestDiffer.ComputeHash(payload);
                    existing.IsDirty = true;
                }
                else
                {
                    LevelDescriptor descriptor = new LevelDescriptor
                    {
                        id = id,
                        index = Documents.Count,
                        difficulty = 1,
                        file = $"levels/{id}.json",
                        hash = LevelManifestDiffer.ComputeHash(payload)
                    };

                    LevelDocument added = new LevelDocument
                    {
                        Descriptor = descriptor,
                        PayloadJson = payload,
                        FilePath = Path.GetFullPath(Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar))),
                        IsDirty = true
                    };

                    Manifest.levels.Add(descriptor);
                    Documents.Add(added);
                    _persistedIds[added] = descriptor.id;
                    byId[id] = added;
                }

                imported++;
            }

            ReindexLevels();
            return imported;
        }

        public string SerializeRemoteConfigJson()
        {
            return JsonConvert.SerializeObject(RemoteConfig ?? new RemoteConfigData(), Formatting.Indented);
        }

        public bool TryApplyRemoteConfigJson(string json, out string error)
        {
            try
            {
                RemoteConfigData parsed = JsonConvert.DeserializeObject<RemoteConfigData>(json);
                if (parsed == null)
                {
                    error = "Remote config JSON deserialized to null.";
                    return false;
                }

                RemoteConfig = parsed;
                error = null;
                return true;
            }
            catch (JsonException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public string ResolveWorkspaceFullPath()
        {
            string relativeUnderAssets = WorkspaceAssetPath.Length > "Assets".Length
                ? WorkspaceAssetPath.Substring("Assets/".Length)
                : string.Empty;

            return string.IsNullOrEmpty(relativeUnderAssets)
                ? Path.GetFullPath(Application.dataPath)
                : Path.GetFullPath(Path.Combine(Application.dataPath, relativeUnderAssets));
        }

        private string ResolveRelativeFileForSave(LevelDocument doc)
        {
            LevelDescriptor descriptor = doc.Descriptor;
            bool idChanged = _persistedIds.TryGetValue(doc, out string persistedId)
                && !string.Equals(persistedId, descriptor.id, StringComparison.Ordinal);

            if (string.IsNullOrWhiteSpace(descriptor.file) || idChanged)
            {
                return $"levels/{descriptor.id}.json";
            }

            return descriptor.file.Replace('\\', '/');
        }

        private static string NormalizePublishedRelativeFile(string relativeFile)
        {
            string normalized = (relativeFile ?? string.Empty).Replace('\\', '/').TrimStart('/');
            while (normalized.StartsWith("./", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(2);
            }

            if (normalized.StartsWith("levels/", StringComparison.OrdinalIgnoreCase))
            {
                return "levels/" + normalized.Substring("levels/".Length);
            }

            return "levels/" + normalized;
        }

        private static string NormalizePayloadJson(string payloadJson)
        {
            return string.IsNullOrEmpty(payloadJson) ? "{}" : payloadJson;
        }

        private static void DeleteWorkspaceFile(string fullPath)
        {
            if (!File.Exists(fullPath))
            {
                return;
            }

            string normalizedDataPath = NormalizeDirectoryPath(Application.dataPath);
            if (fullPath.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                string relativeToAssets = fullPath.Substring(normalizedDataPath.Length).Replace('\\', '/');
                AssetDatabase.DeleteAsset("Assets/" + relativeToAssets);
            }

            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        private void ReindexLevels()
        {
            for (int i = 0; i < Documents.Count; i++)
            {
                Documents[i].Descriptor.index = i;
            }
        }

        private HashSet<string> CollectCurrentIds()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Documents.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(Documents[i].Descriptor.id))
                {
                    used.Add(Documents[i].Descriptor.id);
                }
            }

            return used;
        }

        private void ResetState()
        {
            Documents.Clear();
            _pendingDeletions.Clear();
            _persistedIds.Clear();
            Manifest = new LevelManifest();
            RemoteConfig = new RemoteConfigData();
        }

        private static RemoteConfigData ReadRemoteConfig(string workspaceFullPath)
        {
            string remoteConfigPath = Path.Combine(workspaceFullPath, "remote_config.json");
            if (File.Exists(remoteConfigPath))
            {
                return JsonConvert.DeserializeObject<RemoteConfigData>(File.ReadAllText(remoteConfigPath)) ?? new RemoteConfigData();
            }

            return new RemoteConfigData();
        }

        private string GenerateUniqueLevelId()
        {
            return GenerateUniqueLevelId(CollectCurrentIds(), Documents.Count);
        }

        private string GenerateUniqueLevelId(HashSet<string> used)
        {
            return GenerateUniqueLevelId(used, Documents.Count);
        }

        private static string GenerateUniqueLevelId(HashSet<string> used, int existingCount)
        {
            int number = Math.Max(existingCount, used.Count) + 1;
            string candidate = $"level_{number:000}";
            while (used.Contains(candidate))
            {
                number++;
                candidate = $"level_{number:000}";
            }

            return candidate;
        }

        private static string NormalizeDirectoryPath(string path)
        {
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full + Path.DirectorySeparatorChar;
        }
    }
}
