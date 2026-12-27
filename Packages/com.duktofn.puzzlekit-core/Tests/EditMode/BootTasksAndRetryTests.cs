using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class BootTasksAndRetryTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<string> _tempDirectories = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();

            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                if (Directory.Exists(_tempDirectories[i]))
                {
                    Directory.Delete(_tempDirectories[i], true);
                }
            }

            _tempDirectories.Clear();
        }

        [UnityTest]
        public IEnumerator BackgroundRetryRunner_RetriesUntilSuccess_AndFiresOperationSucceeded() => UniTask.ToCoroutine(async () =>
        {
            var delays = new List<float>();
            var succeededKeys = new List<string>();
            int attempts = 0;

            using var runner = new BackgroundRetryRunner(
                maxAttempts: 3,
                baseDelaySeconds: 5f,
                delayProvider: (seconds, ct) =>
                {
                    ct.ThrowIfCancellationRequested();
                    delays.Add(seconds);
                    return UniTask.CompletedTask;
                });

            runner.OperationSucceeded += key => succeededKeys.Add(key);
            runner.RegisterFailed("time_sync", _ =>
            {
                attempts++;
                return UniTask.FromResult(attempts >= 3);
            });

            Assert.IsTrue(runner.IsPending("time_sync"));
            Assert.AreEqual(1, runner.PendingCount);

            await runner.RunPendingAsync(CancellationToken.None);

            Assert.AreEqual(3, attempts);
            CollectionAssert.AreEqual(new[] { 5f, 10f, 15f }, delays);
            CollectionAssert.AreEqual(new[] { "time_sync" }, succeededKeys);
            Assert.IsFalse(runner.IsPending("time_sync"));
            Assert.AreEqual(0, runner.PendingCount);
        });

        [UnityTest]
        public IEnumerator BackgroundRetryRunner_StopsCleanlyAtMaxAttempts_WithoutThrowing() => UniTask.ToCoroutine(async () =>
        {
            int attempts = 0;
            bool succeededFired = false;

            using var runner = new BackgroundRetryRunner(
                maxAttempts: 3,
                baseDelaySeconds: 2f,
                delayProvider: (_, _) => UniTask.CompletedTask);

            runner.OperationSucceeded += _ => succeededFired = true;
            runner.RegisterFailed("remote_config", _ =>
            {
                attempts++;
                return UniTask.FromResult(false);
            });

            await runner.RunPendingAsync(CancellationToken.None);

            Assert.AreEqual(3, attempts);
            Assert.IsFalse(succeededFired);
            Assert.IsTrue(runner.IsPending("remote_config"));
            Assert.AreEqual(1, runner.PendingCount);
        });

        [UnityTest]
        public IEnumerator BackgroundRetryRunner_CancelsCleanly_WhenTokenCanceled() => UniTask.ToCoroutine(async () =>
        {
            using var cts = new CancellationTokenSource();
            int operationCalls = 0;

            using var runner = new BackgroundRetryRunner(
                maxAttempts: 3,
                baseDelaySeconds: 5f,
                delayProvider: (_, ct) =>
                {
                    cts.Cancel();
                    ct.ThrowIfCancellationRequested();
                    return UniTask.CompletedTask;
                });

            runner.RegisterFailed("iap_init", _ =>
            {
                operationCalls++;
                return UniTask.FromResult(true);
            });

            bool canceled = false;
            try
            {
                await runner.RunPendingAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Assert.IsTrue(canceled);
            Assert.AreEqual(0, operationCalls);
            Assert.IsTrue(runner.IsPending("iap_init"));
        });

        [UnityTest]
        public IEnumerator BootTasks_WithBootRunner_QueuesFailedStage2Tasks_WhileBootCompletes() => UniTask.ToCoroutine(async () =>
        {
            var saveService = new StubSaveService();
            using var audioService = new AudioService(saveService);
            var analytics = new AnalyticsService();
            var sessionTracker = new SessionTracker(analytics, saveService);
            var timeService = new StubTimeService { ShouldSucceed = false };
            var remoteConfigService = new StubRemoteConfigService { ShouldSucceed = false };
            var consentService = new FakeConsentService();
            var iapService = new StubIapService { ShouldSucceed = false };

            LevelConfig levelConfig = ScriptableObject.CreateInstance<LevelConfig>();
            _createdObjects.Add(levelConfig);
            levelConfig.remoteManifestUrl = "https://example.invalid/levels_manifest.json";

            string tempCacheDir = Path.Combine(Path.GetTempPath(), "PuzzleKit_BootRetry_" + Guid.NewGuid().ToString("N"));
            _tempDirectories.Add(tempCacheDir);

            var levelHttpClient = new StubLevelHttpClient { ShouldSucceed = false };
            var remoteLevelSync = new RemoteLevelSyncService(levelConfig, levelHttpClient, tempCacheDir, "1.0.0");

            using var retryRunner = new BackgroundRetryRunner(
                maxAttempts: 2,
                baseDelaySeconds: 1f,
                delayProvider: (_, _) => UniTask.CompletedTask);

            var bootTasks = new IBootTask[]
            {
                new SaveLoadBootTask(saveService, audioService),
                new SessionStartBootTask(sessionTracker),
                new TimeSyncBootTask(timeService, retryRunner),
                new RemoteConfigBootTask(remoteConfigService, retryRunner),
                new RemoteLevelSyncBootTask(remoteLevelSync, retryRunner),
                new ConsentAndIapBootTask(consentService, iapService, retryRunner)
            };

            BootConfig bootConfig = CreateBootConfig(0.5f, false, "Home", "Gameplay");
            var navigator = new FakeSceneNavigator();
            using var bootRunner = new BootRunner(bootTasks, navigator, bootConfig, saveService);

            await bootRunner.RunAsync(CancellationToken.None);

            Assert.IsTrue(bootRunner.IsCompleted.Value);
            Assert.AreEqual("Home", navigator.CurrentSceneName);
            Assert.IsTrue(saveService.IsLoaded);
            Assert.IsTrue(sessionTracker.IsSessionActive);
            Assert.AreEqual(ConsentStatus.Obtained, consentService.Status);
            Assert.AreEqual(4, retryRunner.PendingCount);
            Assert.IsTrue(retryRunner.IsPending(TimeSyncBootTask.RetryKey));
            Assert.IsTrue(retryRunner.IsPending(RemoteConfigBootTask.RetryKey));
            Assert.IsTrue(retryRunner.IsPending(RemoteLevelSyncBootTask.RetryKey));
            Assert.IsTrue(retryRunner.IsPending(ConsentAndIapBootTask.RetryKey));

            var recovered = new List<string>();
            retryRunner.OperationSucceeded += key => recovered.Add(key);

            timeService.ShouldSucceed = true;
            remoteConfigService.ShouldSucceed = true;
            levelHttpClient.ShouldSucceed = true;
            iapService.ShouldSucceed = true;

            await retryRunner.RunPendingAsync(CancellationToken.None);

            Assert.AreEqual(0, retryRunner.PendingCount);
            Assert.AreEqual(4, recovered.Count);
            Assert.IsTrue(iapService.IsInitialized);
        });

        [UnityTest]
        public IEnumerator ConsentAndIapBootTask_RetriesConsentWhenUnknown_BeforeInitializingIap() => UniTask.ToCoroutine(async () =>
        {
            var consentService = new StubConsentService { ShouldSucceed = false };
            var iapService = new StubIapService { ShouldSucceed = true };
            using var retryRunner = new BackgroundRetryRunner(
                maxAttempts: 2,
                baseDelaySeconds: 0f,
                delayProvider: (_, _) => UniTask.CompletedTask);

            var task = new ConsentAndIapBootTask(consentService, iapService, retryRunner);

            try
            {
                await task.ExecuteAsync(CancellationToken.None);
            }
            catch (IOException)
            {
            }

            Assert.AreEqual(ConsentStatus.Unknown, consentService.Status);
            Assert.IsFalse(iapService.IsInitialized);
            Assert.IsTrue(retryRunner.IsPending(ConsentAndIapBootTask.RetryKey));

            consentService.ShouldSucceed = true;
            await retryRunner.RunPendingAsync(CancellationToken.None);

            Assert.AreEqual(2, consentService.RequestCount);
            Assert.AreEqual(ConsentStatus.Obtained, consentService.Status);
            Assert.IsTrue(iapService.IsInitialized);
            Assert.IsFalse(retryRunner.IsPending(ConsentAndIapBootTask.RetryKey));
        });

        private BootConfig CreateBootConfig(float timeoutSeconds, bool firstTimeDirect, string homeScene, string gameplayScene)
        {
            BootConfig config = ScriptableObject.CreateInstance<BootConfig>();
            _createdObjects.Add(config);
            SetPrivateField(config, "_networkStageTimeoutSeconds", timeoutSeconds);
            SetPrivateField(config, "_firstTimeDirectToLevel1", firstTimeDirect);
            SetPrivateField(config, "_homeSceneName", homeScene);
            SetPrivateField(config, "_gameplaySceneName", gameplayScene);
            return config;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private sealed class FakeSceneNavigator : ISceneNavigator
        {
            public string CurrentSceneName { get; private set; }

            public UniTask LoadSceneAsync(string sceneName, CancellationToken ct)
            {
                CurrentSceneName = sceneName;
                return UniTask.CompletedTask;
            }
        }

        private sealed class StubSaveService : ISaveService
        {
            public bool IsLoaded { get; private set; }
            public PlayerSaveState State { get; } = new PlayerSaveState();
            public event Action StateReloaded;

            public UniTask LoadAsync(CancellationToken ct)
            {
                IsLoaded = true;
                StateReloaded?.Invoke();
                return UniTask.CompletedTask;
            }

            public UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct) => UniTask.FromResult(true);
            public bool SaveImmediate(SaveReason reason) => true;
            public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true) => new DummyDisposable();
            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }
            public void WipeAll() => StateReloaded?.Invoke();

            private sealed class DummyDisposable : IDisposable
            {
                public void Dispose() { }
            }
        }

        private sealed class StubConsentService : IConsentService
        {
            public bool ShouldSucceed { get; set; }
            public int RequestCount { get; private set; }
            public bool RequiresPrivacyOptions => false;
            public ConsentStatus Status { get; private set; } = ConsentStatus.Unknown;

            public UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct)
            {
                RequestCount++;
                if (!ShouldSucceed)
                {
                    throw new IOException("Consent offline");
                }

                Status = ConsentStatus.Obtained;
                return UniTask.FromResult(Status);
            }

            public UniTask ShowPrivacyOptionsAsync(CancellationToken ct) => UniTask.CompletedTask;
        }

        private sealed class StubTimeService : ITimeService
        {
            public bool ShouldSucceed { get; set; }
            public bool IsTimeVerified { get; private set; }
            public DateTime UtcNow => DateTime.UtcNow;
            public TimeSpan DebugOffset { get; set; }

            public UniTask<bool> SyncAsync(CancellationToken ct)
            {
                IsTimeVerified = ShouldSucceed;
                return UniTask.FromResult(ShouldSucceed);
            }
        }

        private sealed class StubRemoteConfigService : IRemoteConfigService
        {
            public bool ShouldSucceed { get; set; }
            public bool IsFetched { get; private set; }

            public UniTask<bool> FetchAsync(CancellationToken ct)
            {
                IsFetched = ShouldSucceed;
                return UniTask.FromResult(ShouldSucceed);
            }

            public bool TryGetOverride<T>(string key, out T value)
            {
                value = default;
                return false;
            }
        }

        private sealed class StubLevelHttpClient : ILevelHttpClient
        {
            private const string LevelJson = "{\"id\":\"lvl_1\"}";
            public bool ShouldSucceed { get; set; }

            public UniTask<string> GetTextAsync(string url, float timeoutSeconds, CancellationToken ct)
            {
                if (!ShouldSucceed)
                {
                    throw new IOException("Offline");
                }

                if (url.EndsWith("levels_manifest.json", StringComparison.Ordinal))
                {
                    string hash = LevelManifestDiffer.ComputeHash(LevelJson);
                    return UniTask.FromResult(
                        $"{{\"schemaVersion\":1,\"minClientVersion\":\"1.0.0\",\"contentVersion\":1,\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"level_001.json\",\"hash\":\"{hash}\"}}]}}");
                }

                return UniTask.FromResult(LevelJson);
            }
        }

        private sealed class StubIapService : IIapService
        {
            public bool ShouldSucceed { get; set; }
            public bool IsInitialized { get; private set; }

            public UniTask InitializeAsync(CancellationToken ct)
            {
                IsInitialized = ShouldSucceed;
                return UniTask.CompletedTask;
            }

            public ProductInfo GetProduct(string productId) => default;
            public UniTask<PurchaseResult> PurchaseAsync(string productId, CancellationToken ct) => UniTask.FromResult(default(PurchaseResult));
            public UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct) => UniTask.FromResult(new RestoreResult(true, Array.Empty<string>()));
            public bool HasEntitlement(string productId) => false;
        }
    }
}
