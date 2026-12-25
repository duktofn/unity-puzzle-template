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

            string normalized = path.Replace('\\', '/').Trim();
            if (normalized.Contains(".."))
            {
                return false;
            }

            if (normalized.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(normalized, "Packages", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return string.Equals(normalized, "Assets", StringComparison.Ordinal)
                || normalized.StartsWith("Assets/", StringComparison.Ordinal);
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
            Documents.Clear();
            string workspaceFullPath = ResolveWorkspaceFullPath();

            string manifestPath = Path.Combine(workspaceFullPath, "levels_manifest.json");
            if (File.Exists(manifestPath))
            {
                Manifest = JsonConvert.DeserializeObject<LevelManifest>(File.ReadAllText(manifestPath)) ?? new LevelManifest();
            }
            else
            {
                Manifest = new LevelManifest();
            }

            if (Manifest.levels == null)
            {
                Manifest.levels = new List<LevelDescriptor>();
            }

            for (int i = 0; i < Manifest.levels.Count; i++)
            {
                LevelDescriptor descriptor = Manifest.levels[i];
                if (descriptor == null)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(descriptor.file))
                {
                    descriptor.file = $"levels/{descriptor.id}.json";
                }

                string levelFullPath = Path.Combine(workspaceFullPath, descriptor.file.Replace('/', Path.DirectorySeparatorChar));
                string payload = File.Exists(levelFullPath) ? File.ReadAllText(levelFullPath) : "{}";

                Documents.Add(new LevelDocument
                {
                    Descriptor = descriptor,
                    PayloadJson = payload,
                    FilePath = levelFullPath,
                    IsDirty = false
                });
            }

            string remoteConfigPath = Path.Combine(workspaceFullPath, "remote_config.json");
            if (File.Exists(remoteConfigPath))
            {
                RemoteConfig = JsonConvert.DeserializeObject<RemoteConfigData>(File.ReadAllText(remoteConfigPath)) ?? new RemoteConfigData();
            }
            else
            {
                RemoteConfig = new RemoteConfigData();
            }

            ReindexLevels();
        }

        public void SaveAll()
        {
            if (!IsValidAssetsRelativePath(WorkspaceAssetPath))
            {
                throw new InvalidOperationException($"Refusing to save outside 'Assets/': '{WorkspaceAssetPath}'.");
            }

            string workspaceFullPath = ResolveWorkspaceFullPath();
            Directory.CreateDirectory(workspaceFullPath);

            ReindexLevels();
            Manifest.levels.Clear();

            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                if (string.IsNullOrWhiteSpace(descriptor.id))
                {
                    descriptor.id = GenerateUniqueLevelId();
                }

                descriptor.index = i;
                descriptor.file = $"levels/{descriptor.id}.json";
                descriptor.hash = LevelManifestDiffer.ComputeHash(doc.PayloadJson ?? string.Empty);

                string levelFullPath = Path.Combine(workspaceFullPath, descriptor.file.Replace('/', Path.DirectorySeparatorChar));
                string levelDir = Path.GetDirectoryName(levelFullPath);
                if (!string.IsNullOrEmpty(levelDir))
                {
                    Directory.CreateDirectory(levelDir);
                }

                File.WriteAllText(levelFullPath, doc.PayloadJson ?? "{}");
                doc.FilePath = levelFullPath;
                doc.IsDirty = false;
                Manifest.levels.Add(descriptor);
            }

            Manifest.updatedUtc = DateTime.UtcNow.ToString("O");
            File.WriteAllText(Path.Combine(workspaceFullPath, "levels_manifest.json"), JsonConvert.SerializeObject(Manifest, Formatting.Indented));
            File.WriteAllText(Path.Combine(workspaceFullPath, "remote_config.json"), SerializeRemoteConfigJson());
            AssetDatabase.Refresh();
        }

        public LevelDocument AddLevel(string payloadJson)
        {
            string id = GenerateUniqueLevelId();
            string payload = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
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
                FilePath = Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar)),
                IsDirty = true
            };

            Manifest.levels.Add(descriptor);
            Documents.Add(doc);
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
            string payload = source.PayloadJson ?? "{}";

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
                FilePath = Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar)),
                IsDirty = true
            };

            int insertIndex = index + 1;
            Manifest.levels.Insert(insertIndex, descriptor);
            Documents.Insert(insertIndex, clone);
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
            if (!string.IsNullOrEmpty(doc.FilePath) && File.Exists(doc.FilePath))
            {
                File.Delete(doc.FilePath);
            }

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
            ReindexLevels();
            Dictionary<string, string> levelFiles = new Dictionary<string, string>(StringComparer.Ordinal);
            Manifest.levels.Clear();

            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                LevelDescriptor descriptor = doc.Descriptor;
                descriptor.index = i;
                descriptor.file = $"levels/{descriptor.id}.json";
                descriptor.hash = LevelManifestDiffer.ComputeHash(doc.PayloadJson ?? string.Empty);
                Manifest.levels.Add(descriptor);
                levelFiles[descriptor.file] = doc.PayloadJson ?? "{}";
            }

            Manifest.updatedUtc = DateTime.UtcNow.ToString("O");

            return new PublishBundle
            {
                ManifestJson = JsonConvert.SerializeObject(Manifest, Formatting.Indented),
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

            Directory.CreateDirectory(fullTarget);
            for (int i = 0; i < Documents.Count; i++)
            {
                LevelDocument doc = Documents[i];
                string filePath = Path.Combine(fullTarget, $"{doc.Descriptor.id}.json");
                File.WriteAllText(filePath, doc.PayloadJson ?? "{}");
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

            Dictionary<string, LevelDocument> byId = new Dictionary<string, LevelDocument>(StringComparer.Ordinal);
            for (int i = 0; i < Documents.Count; i++)
            {
                byId[Documents[i].Descriptor.id] = Documents[i];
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
                string payload = File.ReadAllText(files[i]);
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
                        FilePath = Path.Combine(ResolveWorkspaceFullPath(), descriptor.file.Replace('/', Path.DirectorySeparatorChar)),
                        IsDirty = true
                    };

                    Manifest.levels.Add(descriptor);
                    Documents.Add(added);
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

        private void ReindexLevels()
        {
            for (int i = 0; i < Documents.Count; i++)
            {
                Documents[i].Descriptor.index = i;
            }
        }

        private string GenerateUniqueLevelId()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Documents.Count; i++)
            {
                used.Add(Documents[i].Descriptor.id);
            }

            int number = Documents.Count + 1;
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
