using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace PuzzleKit.Core
{
    public sealed class BuiltInLevelDataProvider : ILevelDataProvider
    {
        private const string ManifestFileName = "levels_manifest.json";

        private readonly string _rootDirectory;
        private LevelManifest _cachedManifest;

        public BuiltInLevelDataProvider(LevelConfig config)
            : this(Path.Combine(Application.streamingAssetsPath, config.builtInLevelsSubfolder))
        {
        }

        public BuiltInLevelDataProvider(string rootDirectory)
        {
            _rootDirectory = rootDirectory;
        }

        public async UniTask<LevelManifest> GetManifestAsync(CancellationToken ct)
        {
            if (_cachedManifest != null)
            {
                return _cachedManifest;
            }

            string json = await ReadTextAsync(ManifestFileName, ct);
            LevelManifest manifest = JsonConvert.DeserializeObject<LevelManifest>(json);
            if (manifest == null)
            {
                throw new InvalidDataException("Built-in level manifest is invalid.");
            }

            _cachedManifest = manifest;
            return _cachedManifest;
        }

        public async UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct)
        {
            LevelManifest manifest = await GetManifestAsync(ct);
            LevelDescriptor descriptor = FindDescriptor(manifest, levelId);
            if (descriptor == null || string.IsNullOrEmpty(descriptor.file))
            {
                throw new FileNotFoundException($"Built-in level '{levelId}' not found in manifest.");
            }

            return await ReadTextAsync(descriptor.file, ct);
        }

        private async UniTask<string> ReadTextAsync(string relativePath, CancellationToken ct)
        {
            string normalizedPath = relativePath.Replace('\\', '/').TrimStart('/');
            if (_rootDirectory.Contains("://"))
            {
                string url = $"{_rootDirectory.TrimEnd('/')}/{normalizedPath}";
                using UnityWebRequest request = UnityWebRequest.Get(url);
                await request.SendWebRequest().WithCancellation(ct);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new IOException(request.error);
                }

                return request.downloadHandler.text;
            }

            string fullPath = Path.Combine(_rootDirectory, normalizedPath);
            return await File.ReadAllTextAsync(fullPath, ct);
        }

        private static LevelDescriptor FindDescriptor(LevelManifest manifest, string levelId)
        {
            if (manifest.levels == null)
            {
                return null;
            }

            for (int i = 0; i < manifest.levels.Count; i++)
            {
                LevelDescriptor entry = manifest.levels[i];
                if (entry != null && string.Equals(entry.id, levelId, StringComparison.Ordinal))
                {
                    return entry;
                }
            }

            return null;
        }
    }
}
