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
        private readonly object _fileIoLock = new object();
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();
        private CancellationTokenSource _debounceCts;
        private long _writeVersion;
        private long _appliedVersion;
        private long _invalidatedVersion;
        private int _batchDepth;
        private bool _hasPendingBatchSave;
        private SaveReason _pendingBatchReason;
        private bool _isDisposed;

        public bool IsLoaded { get; private set; }
        public PlayerSaveState State { get; private set; }
        public event Action StateReloaded;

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
            if (_isDisposed)
            {
                return;
            }

            if (!TryCreateLinkedCts(ct, out CancellationTokenSource linkedCts))
            {
                return;
            }

            using (linkedCts)
            {
                int targetVersion = _config.CurrentSchemaVersion;
                string key = _config.ObfuscationKey;
                CancellationToken effectiveCt = linkedCts.Token;
                effectiveCt.ThrowIfCancellationRequested();
                CancelDebounce();
                long opVersion = Interlocked.Increment(ref _writeVersion);

                PlayerSaveState loaded;
#if UNITY_WEBGL
                lock (_fileIoLock)
                {
                    effectiveCt.ThrowIfCancellationRequested();
                    loaded = ReadWithFallback(targetVersion, key);
                    effectiveCt.ThrowIfCancellationRequested();
                    _appliedVersion = Math.Max(_appliedVersion, opVersion);
                    _invalidatedVersion = Math.Max(_invalidatedVersion, opVersion);
                }
#else
                loaded = await Task.Run(() =>
                {
                    lock (_fileIoLock)
                    {
                        effectiveCt.ThrowIfCancellationRequested();
                        PlayerSaveState read = ReadWithFallback(targetVersion, key);
                        effectiveCt.ThrowIfCancellationRequested();
                        _appliedVersion = Math.Max(_appliedVersion, opVersion);
                        _invalidatedVersion = Math.Max(_invalidatedVersion, opVersion);
                        return read;
                    }
                }, effectiveCt);
#endif
                if (_isDisposed || Interlocked.Read(ref _writeVersion) != opVersion)
                {
                    return;
                }

                ct.ThrowIfCancellationRequested();

                State = loaded;
                IsLoaded = true;
                RestoreRegisteredSections();
            }

            StateReloaded?.Invoke();
        }

        public async UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct)
        {
            if (!IsLoaded || _isDisposed)
            {
                _messageBus?.Publish(new SaveCompletedMessage(reason, false));
                return false;
            }

            if (_batchDepth > 0)
            {
                ct.ThrowIfCancellationRequested();
                _hasPendingBatchSave = true;
                _pendingBatchReason = reason;
                return true;
            }

            if (!TryCreateLinkedCts(ct, out CancellationTokenSource linkedCts))
            {
                _messageBus?.Publish(new SaveCompletedMessage(reason, false));
                return false;
            }

            bool succeeded = false;
            using (linkedCts)
            {
                CancellationToken effectiveCt = linkedCts.Token;
                effectiveCt.ThrowIfCancellationRequested();
                int targetVersion = _config.CurrentSchemaVersion;
                bool obfuscate = _config.EnableObfuscation;
                string key = _config.ObfuscationKey;

                State.schemaVersion = targetVersion;
                State.updatedUtc = DateTime.UtcNow.ToString("O");
                CaptureRegisteredSections();
                string plainJson = JsonConvert.SerializeObject(State, Formatting.None);
                long writeVersion = Interlocked.Increment(ref _writeVersion);

                try
                {
#if UNITY_WEBGL
                    lock (_fileIoLock)
                    {
                        effectiveCt.ThrowIfCancellationRequested();
                        if (writeVersion > _appliedVersion)
                        {
                            WriteAtomic(plainJson, targetVersion, obfuscate, key);
                            _appliedVersion = writeVersion;
                            succeeded = true;
                        }
                        else
                        {
                            succeeded = _invalidatedVersion < writeVersion;
                        }
                    }
#else
                    succeeded = await Task.Run(() =>
                    {
                        lock (_fileIoLock)
                        {
                            effectiveCt.ThrowIfCancellationRequested();
                            if (writeVersion > _appliedVersion)
                            {
                                WriteAtomic(plainJson, targetVersion, obfuscate, key);
                                _appliedVersion = writeVersion;
                                return true;
                            }

                            return _invalidatedVersion < writeVersion;
                        }
                    }, effectiveCt);
#endif
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[JsonSaveService] Failed to save ({reason}): {ex.Message}");
                }
            }

            _messageBus?.Publish(new SaveCompletedMessage(reason, succeeded));
            return succeeded;
        }

        public bool SaveImmediate(SaveReason reason)
        {
            CancelDebounce();
            if (!IsLoaded || _isDisposed)
            {
                _messageBus?.Publish(new SaveCompletedMessage(reason, false));
                return false;
            }

            bool succeeded = false;
            int targetVersion = _config.CurrentSchemaVersion;
            bool obfuscate = _config.EnableObfuscation;
            string key = _config.ObfuscationKey;

            State.schemaVersion = targetVersion;
            State.updatedUtc = DateTime.UtcNow.ToString("O");
            CaptureRegisteredSections();
            string plainJson = JsonConvert.SerializeObject(State, Formatting.None);
            long writeVersion = Interlocked.Increment(ref _writeVersion);

            try
            {
                lock (_fileIoLock)
                {
                    if (writeVersion > _appliedVersion)
                    {
                        WriteAtomic(plainJson, targetVersion, obfuscate, key);
                        _appliedVersion = writeVersion;
                    }

                    succeeded = _invalidatedVersion < writeVersion;
                }

                if (succeeded)
                {
                    _hasPendingBatchSave = false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[JsonSaveService] Failed to save immediately ({reason}): {ex.Message}");
            }

            _messageBus?.Publish(new SaveCompletedMessage(reason, succeeded));
            return succeeded;
        }

        public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true)
        {
            if (_isDisposed)
            {
                return NoOpDisposable.Instance;
            }

            _batchDepth++;
            return new SaveBatchScope(this, autoSaveOnDispose);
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
                DeserializeSectionSafe(section, json);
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
            if (!IsLoaded || _isDisposed)
            {
                return;
            }

            if (_batchDepth > 0)
            {
                _hasPendingBatchSave = true;
                _pendingBatchReason = reason;
                return;
            }

            CancelDebounce();
            if (!TryCreateLinkedCts(CancellationToken.None, out _debounceCts))
            {
                return;
            }

            RunDebouncedSaveAsync(reason, _config.SettingsDebounceSeconds, _debounceCts.Token).Forget();
        }

        public void WipeAll()
        {
            CancelDebounce();
            _hasPendingBatchSave = false;
            long opVersion = Interlocked.Increment(ref _writeVersion);

            lock (_fileIoLock)
            {
                DeleteFileIfExists(_mainPath);
                DeleteFileIfExists(_bakPath);
                DeleteFileIfExists(_tmpPath);
                _appliedVersion = Math.Max(_appliedVersion, opVersion);
                _invalidatedVersion = Math.Max(_invalidatedVersion, opVersion);
            }

            State = CreateDefaultState(_config.CurrentSchemaVersion);
            foreach (ISaveSection section in _sections.Values)
            {
                section.ResetToDefault();
            }

            StateReloaded?.Invoke();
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

            long opVersion = Interlocked.Increment(ref _writeVersion);
            lock (_fileIoLock)
            {
                _appliedVersion = Math.Max(_appliedVersion, opVersion);
                _invalidatedVersion = Math.Max(_invalidatedVersion, opVersion);
            }

            _disposeCts.Dispose();
        }

        private bool TryCreateLinkedCts(CancellationToken ct, out CancellationTokenSource linkedCts)
        {
            if (_isDisposed)
            {
                linkedCts = null;
                return false;
            }

            try
            {
                linkedCts = ct.CanBeCanceled
                    ? CancellationTokenSource.CreateLinkedTokenSource(ct, _disposeCts.Token)
                    : CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
                return true;
            }
            catch (ObjectDisposedException)
            {
                linkedCts = null;
                return false;
            }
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
                try
                {
                    State.customSections[section.SectionKey] = section.SerializeJson();
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[JsonSaveService] Failed serializing section '{section.SectionKey}': {ex.Message}");
                }
            }
        }

        private void RestoreRegisteredSections()
        {
            foreach (ISaveSection section in _sections.Values)
            {
                if (State.customSections.TryGetValue(section.SectionKey, out string json) && !string.IsNullOrEmpty(json))
                {
                    DeserializeSectionSafe(section, json);
                }
                else
                {
                    section.ResetToDefault();
                }
            }
        }

        private static void DeserializeSectionSafe(ISaveSection section, string json)
        {
            try
            {
                section.DeserializeJson(json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[JsonSaveService] Failed deserializing section '{section.SectionKey}': {ex.Message}");
                section.ResetToDefault();
            }
        }

        private void EndSaveBatch(bool autoSaveOnDispose)
        {
            if (_batchDepth <= 0)
            {
                return;
            }

            _batchDepth--;
            if (_batchDepth == 0 && _hasPendingBatchSave)
            {
                SaveReason reason = _pendingBatchReason;
                _hasPendingBatchSave = false;
                if (autoSaveOnDispose && IsLoaded && !_isDisposed)
                {
                    SaveAsync(reason, CancellationToken.None).Forget();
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

        private sealed class SaveBatchScope : IDisposable
        {
            private JsonSaveService _owner;
            private readonly bool _autoSaveOnDispose;

            public SaveBatchScope(JsonSaveService owner, bool autoSaveOnDispose)
            {
                _owner = owner;
                _autoSaveOnDispose = autoSaveOnDispose;
            }

            public void Dispose()
            {
                JsonSaveService owner = Interlocked.Exchange(ref _owner, null);
                owner?.EndSaveBatch(_autoSaveOnDispose);
            }
        }
    }
}
