using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class CompositeLevelDataProvider : ILevelDataProvider
    {
        private readonly RemoteLevelSyncService _remoteSync;
        private readonly ILevelDataProvider _builtInProvider;
        private LevelManifest _activeManifest;
        private bool _usingCachedManifest;

        public CompositeLevelDataProvider(RemoteLevelSyncService remoteSync, ILevelDataProvider builtInProvider)
        {
            _remoteSync = remoteSync;
            _builtInProvider = builtInProvider;
        }

        public async UniTask<LevelManifest> GetManifestAsync(CancellationToken ct)
        {
            LevelManifest cached = _remoteSync?.TryReadCachedManifest();
            if (cached != null && cached.levels != null && cached.levels.Count > 0)
            {
                _activeManifest = cached;
                _usingCachedManifest = true;
                return _activeManifest;
            }

            _activeManifest = await _builtInProvider.GetManifestAsync(ct);
            _usingCachedManifest = false;
            return _activeManifest;
        }

        public async UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct)
        {
            LevelManifest manifest = _activeManifest ?? await GetManifestAsync(ct);

            if (_usingCachedManifest && _remoteSync != null)
            {
                LevelDescriptor descriptor = FindDescriptor(manifest, levelId);
                if (descriptor != null && !string.IsNullOrEmpty(descriptor.file))
                {
                    string cachedJson = _remoteSync.TryReadCachedLevelJson(descriptor.file);
                    if (cachedJson != null && IsHashValid(cachedJson, descriptor.hash))
                    {
                        return cachedJson;
                    }
                }
            }

            return await _builtInProvider.LoadLevelJsonAsync(levelId, ct);
        }

        private static bool IsHashValid(string json, string expectedHash)
        {
            if (string.IsNullOrEmpty(expectedHash))
            {
                return true;
            }

            return string.Equals(
                LevelManifestDiffer.ComputeHash(json),
                expectedHash,
                StringComparison.OrdinalIgnoreCase);
        }

        private static LevelDescriptor FindDescriptor(LevelManifest manifest, string levelId)
        {
            if (manifest?.levels == null)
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
