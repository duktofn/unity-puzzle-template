using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class JsonSaveService : ISaveService, IDisposable
    {
        private readonly string _saveDirectory;
        private readonly SaveConfig _config;
        private readonly SaveMigrationPipeline _migrationPipeline;
        private readonly IMessageBus _messageBus;
        private readonly string _mainPath;
        private readonly string _tmpPath;
        private readonly string _bakPath;
        private readonly Dictionary<string, ISaveSection> _sections = new Dictionary<string, ISaveSection>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _ioLock = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();
        private CancellationTokenSource _debounceCts;
        private bool _isDisposed;

        public bool IsLoaded { get; private set; }
        public PlayerSaveState State { get; private set; }

        public JsonSaveService(
            string saveDirectory,
            SaveConfig config,
            IEnumerable<ISaveMigration> migrations = null,
            IMessageBus messageBus = null)
        {
            if (string.IsNullOrWhiteSpace(saveDirectory))
            {
                throw new ArgumentException("Save directory cannot be empty.", nameof(saveDirectory));
            }

            _config = config != null ? config : throw new ArgumentNullException(nameof(config));
            _saveDirectory = saveDirectory;
            _migrationPipeline = new SaveMigrationPipeline(migrations);
            _messageBus = messageBus;
            _mainPath = Path.Combine(_saveDirectory, _config.FileName);
            _tmpPath = _mainPath + ".tmp";
            _bakPath = _mainPath + ".bak";
            State = CreateDefaultState(_config.CurrentSchemaVersion);
        }

        public async UniTask LoadAsync(CancellationToken ct)
        {
            int targetVersion = _config.CurrentSchemaVersion;
            string key = _config.ObfuscationKey;

            await _ioLock.WaitAsync(ct);
            try
            {
                PlayerSaveState loaded;
#if UNITY_WEBGL
                loaded = ReadWithFallback(targetVersion, key);
#else
                loaded = await Task.Run(() => ReadWithFallback(targetVersion, key), ct);
#endif
                State = loaded;
                IsLoaded = true;
                RestoreRegisteredSections();
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public async UniTask SaveAsync(SaveReason reason, CancellationToken ct)
        {
            await _ioLock.WaitAsync(ct);
            try
            {
                int targetVersion = _config.CurrentSchemaVersion;
                bool obfuscate = _config.EnableObfuscation;
                string key = _config.ObfuscationKey;

                State.schemaVersion = targetVersion;
                State.updatedUtc = DateTime.UtcNow.ToString("O");
                CaptureRegisteredSections();
                string plainJson = JsonConvert.SerializeObject(State, Formatting.None);

                bool succeeded = false;
                try
                {
#if UNITY_WEBGL
                    WriteAtomic(plainJson, targetVersion, obfuscate, key);
#else
                    await Task.Run(() => WriteAtomic(plainJson, targetVersion, obfuscate, key), ct);
#endif
                    succeeded = true;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[JsonSaveService] Failed to save ({reason}): {ex.Message}");
                }

                _messageBus?.Publish(new SaveCompletedMessage(reason, succeeded));
            }
            finally
            {
                _ioLock.Release();
            }
        }

        public void RegisterSection(ISaveSection section)
        {
            if (section == null || string.IsNullOrEmpty(section.SectionKey))
            {
                return;
            }

            _sections[section.SectionKey] = section;
            if (IsLoaded && State.customSections.TryGetValue(section.SectionKey, out string json) && !string.IsNullOrEmpty(json))
            {
                section.DeserializeJson(json);
            }
        }

        public void UnregisterSection(string sectionKey)
        {
            if (!string.IsNullOrEmpty(sectionKey))
            {
                _sections.Remove(sectionKey);
            }
        }

        public void RequestDebouncedSave(SaveReason reason)
        {
            if (_isDisposed)
            {
                return;
            }

            CancelDebounce();
            _debounceCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
            RunDebouncedSaveAsync(reason, _config.SettingsDebounceSeconds, _debounceCts.Token).Forget();
        }

        public void WipeAll()
        {
            CancelDebounce();
            DeleteFileIfExists(_mainPath);
            DeleteFileIfExists(_bakPath);
            DeleteFileIfExists(_tmpPath);

            State = CreateDefaultState(_config.CurrentSchemaVersion);
            foreach (ISaveSection section in _sections.Values)
            {
                section.ResetToDefault();
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            CancelDebounce();
            _disposeCts.Cancel();
            _disposeCts.Dispose();
            _ioLock.Dispose();
        }

        private async UniTaskVoid RunDebouncedSaveAsync(SaveReason reason, float delaySeconds, CancellationToken ct)
        {
            if (delaySeconds > 0f)
            {
                bool canceled = await UniTask.Delay(
                    TimeSpan.FromSeconds(delaySeconds),
                    DelayType.UnscaledDeltaTime,
                    PlayerLoopTiming.Update,
                    ct).SuppressCancellationThrow();

                if (canceled)
                {
                    return;
                }
            }

            try
            {
                await SaveAsync(reason, ct);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private PlayerSaveState ReadWithFallback(int targetVersion, string key)
        {
            if (TryReadFile(_mainPath, targetVersion, key, true, out PlayerSaveState state))
            {
                return state;
            }

            if (TryReadFile(_bakPath, targetVersion, key, false, out state))
            {
                Debug.LogWarning("[JsonSaveService] Main save unavailable or invalid; recovered from backup.");
                return state;
            }

            return CreateDefaultState(targetVersion);
        }

        private bool TryReadFile(string path, int targetVersion, string key, bool backupBeforeMigration, out PlayerSaveState state)
        {
            state = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                SaveEnvelope envelope = JsonConvert.DeserializeObject<SaveEnvelope>(raw);
                if (envelope == null || string.IsNullOrEmpty(envelope.payload))
                {
                    return false;
                }

                if (!SaveIntegrityUtility.VerifyChecksum(envelope.payload, key, envelope.checksum))
                {
                    return false;
                }

                string plainJson;
                if (envelope.obfuscated)
                {
                    if (!SaveIntegrityUtility.TryDecodePayload(envelope.payload, key, out plainJson))
                    {
                        return false;
                    }
                }
                else
                {
                    plainJson = envelope.payload;
                }

                JObject root = JObject.Parse(plainJson);
                int savedVersion = envelope.schemaVersion;
                if (!_migrationPipeline.TryMigrate(root, savedVersion, targetVersion, out string error))
                {
                    Debug.LogError($"[JsonSaveService] Migration failed for {path}: {error}");
                    return false;
                }

                if (backupBeforeMigration && savedVersion < targetVersion)
                {
                    File.Copy(path, _bakPath, true);
                }

                PlayerSaveState deserialized = root.ToObject<PlayerSaveState>();
                if (deserialized == null)
                {
                    return false;
                }

                NormalizeState(deserialized, targetVersion);
                state = deserialized;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonSaveService] Failed reading save file {path}: {ex.Message}");
                return false;
            }
        }

        private void WriteAtomic(string plainJson, int targetVersion, bool obfuscate, string key)
        {
            Directory.CreateDirectory(_saveDirectory);

            string payload = obfuscate ? SaveIntegrityUtility.EncodePayload(plainJson, key) : plainJson;
            string checksum = SaveIntegrityUtility.ComputeChecksum(payload, key);

            var envelope = new SaveEnvelope
            {
                schemaVersion = targetVersion,
                checksum = checksum,
                payload = payload,
                obfuscated = obfuscate
            };

            Formatting formatting = obfuscate ? Formatting.None : Formatting.Indented;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(envelope, formatting));

            using (var stream = new FileStream(_tmpPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }

            if (File.Exists(_mainPath))
            {
                File.Replace(_tmpPath, _mainPath, _bakPath, true);
            }
            else
            {
                File.Move(_tmpPath, _mainPath);
            }
        }

        private void CaptureRegisteredSections()
        {
            foreach (ISaveSection section in _sections.Values)
            {
                State.customSections[section.SectionKey] = section.SerializeJson();
            }
        }

        private void RestoreRegisteredSections()
        {
            foreach (ISaveSection section in _sections.Values)
            {
                if (State.customSections.TryGetValue(section.SectionKey, out string json) && !string.IsNullOrEmpty(json))
                {
                    section.DeserializeJson(json);
                }
                else
                {
                    section.ResetToDefault();
                }
            }
        }

        private void CancelDebounce()
        {
            if (_debounceCts == null)
            {
                return;
            }

            _debounceCts.Cancel();
            _debounceCts.Dispose();
            _debounceCts = null;
        }

        private static PlayerSaveState CreateDefaultState(int schemaVersion)
        {
            string nowUtc = DateTime.UtcNow.ToString("O");
            return new PlayerSaveState
            {
                schemaVersion = schemaVersion,
                firstLoginUtc = nowUtc,
                lastLoginUtc = nowUtc,
                updatedUtc = nowUtc
            };
        }

        private static void NormalizeState(PlayerSaveState state, int targetVersion)
        {
            state.schemaVersion = targetVersion;
            state.levelStats ??= new Dictionary<string, LevelStatEntry>();
            state.currencies ??= new Dictionary<string, long>();
            state.inventory ??= new Dictionary<string, int>();
            state.dailyState ??= new DailyRewardSaveState();
            state.weeklyState ??= new WeeklyRewardSaveState();
            state.activeDeals ??= new Dictionary<string, DealSaveState>();
            state.settings ??= new SettingsSaveState();
            state.adState ??= new AdSaveState();
            state.adState.rewardedClaimsToday ??= new Dictionary<string, int>();
            state.entitlements ??= new Dictionary<string, bool>();
            state.processedTransactionIds ??= new List<string>();
            state.customSections ??= new Dictionary<string, string>();
        }

        private static void DeleteFileIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
