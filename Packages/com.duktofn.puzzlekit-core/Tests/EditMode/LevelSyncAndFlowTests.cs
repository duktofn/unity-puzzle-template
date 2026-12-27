using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class LevelSyncAndFlowTests
    {
        private string _tempDir;
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "PuzzleKitTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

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

            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [Test]
        public void LevelManifestDiffer_ReturnsOnlyAddedAndHashChangedDescriptors()
        {
            var local = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_1", file = "lvl_1.json", hash = "aaa" },
                    new LevelDescriptor { id = "lvl_2", file = "lvl_2.json", hash = "bbb" }
                }
            };

            var remote = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_1", file = "lvl_1.json", hash = "aaa" },
                    new LevelDescriptor { id = "lvl_2", file = "lvl_2.json", hash = "bbb_v2" },
                    new LevelDescriptor { id = "lvl_3", file = "lvl_3.json", hash = "ccc" }
                }
            };

            List<LevelDescriptor> diff = LevelManifestDiffer.FindChangedOrAdded(local, remote);

            Assert.AreEqual(2, diff.Count);
            Assert.AreEqual("lvl_2", diff[0].id);
            Assert.AreEqual("lvl_3", diff[1].id);
        }

        [Test]
        public void LevelIndexResolver_LoopFromLevelVsShowComingSoonAndMinClientVersion()
        {
            var loopManifest = new LevelManifest
            {
                endOfLevelsMode = EndOfLevelsMode.LoopFromLevel,
                loopFromIndex = 2,
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "tut_0" },
                    new LevelDescriptor { id = "tut_1" },
                    new LevelDescriptor { id = "lvl_2" },
                    new LevelDescriptor { id = "lvl_3" }
                }
            };

            Assert.AreEqual("tut_0", LevelIndexResolver.Resolve(loopManifest, 0, out bool cs0).id);
            Assert.IsFalse(cs0);
            Assert.AreEqual("lvl_2", LevelIndexResolver.Resolve(loopManifest, 4, out bool cs4).id);
            Assert.IsFalse(cs4);
            Assert.AreEqual("lvl_3", LevelIndexResolver.Resolve(loopManifest, 5, out bool cs5).id);
            Assert.IsFalse(cs5);
            Assert.AreEqual("lvl_2", LevelIndexResolver.Resolve(loopManifest, 6, out bool cs6).id);
            Assert.IsFalse(cs6);

            var comingSoonManifest = new LevelManifest
            {
                endOfLevelsMode = EndOfLevelsMode.ShowComingSoon,
                levels = new List<LevelDescriptor> { new LevelDescriptor { id = "lvl_0" } }
            };

            LevelDescriptor resolved = LevelIndexResolver.Resolve(comingSoonManifest, 1, out bool isComingSoon);
            Assert.IsNull(resolved);
            Assert.IsTrue(isComingSoon);

            Assert.IsTrue(LevelIndexResolver.IsClientVersionCompatible("1.2.0", "1.2.0"));
            Assert.IsTrue(LevelIndexResolver.IsClientVersionCompatible("1.3.0-beta", "1.2.5"));
            Assert.IsFalse(LevelIndexResolver.IsClientVersionCompatible("1.1.9", "1.2.0"));
        }

        [UnityTest]
        public IEnumerator RemoteLevelSyncService_AtomicCacheHashRejectionAndOfflineFallback() => UniTask.ToCoroutine(async () =>
        {
            string builtInDir = Path.Combine(_tempDir, "BuiltIn");
            string cacheDir = Path.Combine(_tempDir, "Cache");
            Directory.CreateDirectory(builtInDir);

            const string builtInLevel = "{\"source\":\"builtin\"}";
            File.WriteAllText(Path.Combine(builtInDir, "lvl_1.json"), builtInLevel);
            File.WriteAllText(
                Path.Combine(builtInDir, "levels_manifest.json"),
                "{\"schemaVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\"}]}");

            var builtInProvider = new BuiltInLevelDataProvider(builtInDir);
            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");

            var offlineClient = new StubHttpClient(shouldThrow: true);
            var offlineSync = new RemoteLevelSyncService(config, offlineClient, cacheDir, "1.0.0");
            Assert.IsFalse(await offlineSync.SyncAsync(CancellationToken.None));

            var offlineComposite = new CompositeLevelDataProvider(offlineSync, builtInProvider);
            Assert.AreEqual(builtInLevel, await offlineComposite.LoadLevelJsonAsync("lvl_1", CancellationToken.None));

            const string remoteLevel = "{\"source\":\"remote\"}";
            string badManifest = "{\"schemaVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"deadbeef\"}]}";
            var badHashClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", badManifest },
                { "https://cdn.example.com/levels/lvl_1.json", remoteLevel }
            });
            var badSync = new RemoteLevelSyncService(config, badHashClient, cacheDir, "1.0.0");
            Assert.IsFalse(await badSync.SyncAsync(CancellationToken.None));
            Assert.IsNull(badSync.TryReadCachedManifest());

            string validHash = LevelManifestDiffer.ComputeHash(remoteLevel);
            string goodManifest = $"{{\"schemaVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{validHash}\"}}]}}";
            var goodClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", goodManifest },
                { "https://cdn.example.com/levels/lvl_1.json", remoteLevel }
            });
            var goodSync = new RemoteLevelSyncService(config, goodClient, cacheDir, "1.0.0");
            Assert.IsTrue(await goodSync.SyncAsync(CancellationToken.None));

            var composite = new CompositeLevelDataProvider(goodSync, builtInProvider);
            LevelManifest activeManifest = await composite.GetManifestAsync(CancellationToken.None);
            Assert.AreEqual(1, activeManifest.levels.Count);
            Assert.AreEqual(remoteLevel, await composite.LoadLevelJsonAsync("lvl_1", CancellationToken.None));
        });

        [UnityTest]
        public IEnumerator LevelFlowController_WinLoseReviveAndBoosterFlows() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" },
                    new LevelDescriptor { id = "lvl_1", index = 1, file = "lvl_1.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();

            InventoryConfig invConfig = ScriptableObject.CreateInstance<InventoryConfig>();
            _createdObjects.Add(invConfig);
            var inventory = new InventoryService(save, invConfig, analytics);
            inventory.Add("hint", 2, "test_setup");

            var session = new FakeRevivableBoosterSession { CanRevive = true };
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            bool used = await controller.TryUseBoosterAsync("hint", CancellationToken.None);
            Assert.IsTrue(used);
            Assert.AreEqual(1, inventory.GetCount("hint"));
            Assert.IsTrue(HasEvent(analytics, "booster_used"));

            bool reviveOffered = false;
            controller.ReviveOffered += (_, __) => reviveOffered = true;

            session.TriggerComplete(new LevelOutcome(false, 5, 10f));
            Assert.IsTrue(reviveOffered);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            Assert.IsFalse(HasEvent(analytics, "level_fail"));

            bool revived = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsTrue(revived);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.IsFalse(HasEvent(analytics, "level_fail"));

            session.TriggerComplete(new LevelOutcome(false, 6, 12f));
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            await controller.DeclineReviveAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.IsTrue(HasEvent(analytics, "level_fail"));
            Assert.AreEqual(0, save.State.currentLevelIndex);
            Assert.AreEqual(1, save.State.levelStats["lvl_0"].fails);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            session.TriggerComplete(new LevelOutcome(true, 4, 8f));
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);
            Assert.IsTrue(HasEvent(analytics, "level_complete"));
            Assert.AreEqual(SaveReason.LevelWin, save.LastSaveReason);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_DoubleTapBoosterStaleReviveAndSyncDispose() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();

            InventoryConfig invConfig = ScriptableObject.CreateInstance<InventoryConfig>();
            _createdObjects.Add(invConfig);
            using var inventory = new InventoryService(save, invConfig, analytics);
            inventory.Add("hint", 2, "test_setup");

            var session = new DeferredRevivableBoosterSession { CanRevive = true };
            var factory = new SingleSessionFactory(session);

            var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus, inventory);
            await controller.StartCurrentLevelAsync(CancellationToken.None);

            UniTask<bool> firstBooster = controller.TryUseBoosterAsync("hint", CancellationToken.None);
            bool secondBooster = await controller.TryUseBoosterAsync("hint", CancellationToken.None);
            Assert.IsFalse(secondBooster);
            Assert.AreEqual(1, session.BoosterCallCount);

            session.CompletePendingBooster(true);
            Assert.IsTrue(await firstBooster);
            Assert.AreEqual(1, inventory.GetCount("hint"));

            session.TriggerComplete(new LevelOutcome(false, 3, 5f));
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);

            UniTask<bool> firstRevive = controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.AreEqual(1, session.LastReviveContext.ReviveCountInAttempt);
            bool secondRevive = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsFalse(secondRevive);
            Assert.AreEqual(1, session.ReviveCallCount);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            session.CompletePendingRevive(true);
            Assert.IsFalse(await firstRevive);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            ((IDisposable)controller).Dispose();
            Assert.AreEqual(LevelFlowState.Idle, controller.State);
            Assert.IsNull(controller.CurrentSession);
            Assert.AreEqual(1, session.DisposeCount);

            session.TriggerComplete(new LevelOutcome(true, 1, 1f));
            Assert.AreEqual(LevelFlowState.Idle, controller.State);
            Assert.AreEqual(0, save.State.currentLevelIndex);
        });

        [UnityTest]
        public IEnumerator RemoteLevelSyncService_PartialFailurePreservesV1CacheAndRejectsUnsafeOrEmptyManifests() => UniTask.ToCoroutine(async () =>
        {
            string cacheDir = Path.Combine(_tempDir, "AtomicCache");
            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");

            const string v1Lvl1 = "{\"version\":1,\"level\":1}";
            const string v1Lvl2 = "{\"version\":1,\"level\":2}";
            string v1Hash1 = LevelManifestDiffer.ComputeHash(v1Lvl1);
            string v1Hash2 = LevelManifestDiffer.ComputeHash(v1Lvl2);
            string v1Manifest = $"{{\"schemaVersion\":1,\"contentVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{v1Hash1}\"}},{{\"id\":\"lvl_2\",\"index\":1,\"file\":\"lvl_2.json\",\"hash\":\"{v1Hash2}\"}}]}}";

            var v1Client = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", v1Manifest },
                { "https://cdn.example.com/levels/lvl_1.json", v1Lvl1 },
                { "https://cdn.example.com/levels/lvl_2.json", v1Lvl2 }
            });
            var v1Sync = new RemoteLevelSyncService(config, v1Client, cacheDir, "1.0.0");
            Assert.IsTrue(await v1Sync.SyncAsync(CancellationToken.None));

            const string v2Lvl1 = "{\"version\":2,\"level\":1}";
            const string v2Lvl2 = "{\"version\":2,\"level\":2}";
            string v2Hash1 = LevelManifestDiffer.ComputeHash(v2Lvl1);
            string v2Manifest = $"{{\"schemaVersion\":1,\"contentVersion\":2,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{v2Hash1}\"}},{{\"id\":\"lvl_2\",\"index\":1,\"file\":\"lvl_2.json\",\"hash\":\"corrupt_hash\"}}]}}";

            var partialFailClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", v2Manifest },
                { "https://cdn.example.com/levels/lvl_1.json", v2Lvl1 },
                { "https://cdn.example.com/levels/lvl_2.json", v2Lvl2 }
            });
            var partialFailSync = new RemoteLevelSyncService(config, partialFailClient, cacheDir, "1.0.0");
            Assert.IsFalse(await partialFailSync.SyncAsync(CancellationToken.None));
            Assert.AreEqual(v1Lvl1, partialFailSync.TryReadCachedLevelJson("lvl_1.json"));
            Assert.AreEqual(v1Lvl2, partialFailSync.TryReadCachedLevelJson("lvl_2.json"));
            Assert.AreEqual(1, partialFailSync.TryReadCachedManifest().contentVersion);
            Assert.AreEqual(0, Directory.GetFiles(cacheDir, "*.stage", SearchOption.AllDirectories).Length);

            var emptyClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", "{\"schemaVersion\":1,\"contentVersion\":3,\"minClientVersion\":\"0.1.0\",\"levels\":[]}" }
            });
            Assert.IsFalse(await new RemoteLevelSyncService(config, emptyClient, cacheDir, "1.0.0").SyncAsync(CancellationToken.None));

            var overwriteManifestClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", "{\"schemaVersion\":1,\"contentVersion\":3,\"minClientVersion\":\"0.1.0\",\"levels\":[{\"id\":\"lvl_1\",\"index\":0,\"file\":\"levels_manifest.json\"}]}" }
            });
            Assert.IsFalse(await new RemoteLevelSyncService(config, overwriteManifestClient, cacheDir, "1.0.0").SyncAsync(CancellationToken.None));

            var urlFileClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", "{\"schemaVersion\":1,\"contentVersion\":3,\"minClientVersion\":\"0.1.0\",\"levels\":[{\"id\":\"lvl_1\",\"index\":0,\"file\":\"https://evil.example.com/lvl_1.json\"}]}" }
            });
            Assert.IsFalse(await new RemoteLevelSyncService(config, urlFileClient, cacheDir, "1.0.0").SyncAsync(CancellationToken.None));

            Assert.AreEqual(1, v1Sync.TryReadCachedManifest().contentVersion);
            Assert.AreEqual(v1Lvl1, v1Sync.TryReadCachedLevelJson("lvl_1.json"));
        });

        [UnityTest]
        public IEnumerator CompositeLevelDataProvider_PrefersBuiltInWhenBuiltInContentVersionIsNewer() => UniTask.ToCoroutine(async () =>
        {
            string builtInDir = Path.Combine(_tempDir, "BuiltInNewer");
            string cacheDir = Path.Combine(_tempDir, "CacheOlder");
            Directory.CreateDirectory(builtInDir);

            const string builtInLevel = "{\"source\":\"builtin_v2\"}";
            File.WriteAllText(Path.Combine(builtInDir, "lvl_1.json"), builtInLevel);
            File.WriteAllText(
                Path.Combine(builtInDir, "levels_manifest.json"),
                "{\"schemaVersion\":1,\"contentVersion\":2,\"minClientVersion\":\"0.1.0\",\"levels\":[{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\"}]}");

            const string remoteLevel = "{\"source\":\"remote_v1\"}";
            string remoteHash = LevelManifestDiffer.ComputeHash(remoteLevel);
            string remoteManifest = $"{{\"schemaVersion\":1,\"contentVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{remoteHash}\"}}]}}";

            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");
            var client = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", remoteManifest },
                { "https://cdn.example.com/levels/lvl_1.json", remoteLevel }
            });

            var sync = new RemoteLevelSyncService(config, client, cacheDir, "1.0.0");
            Assert.IsTrue(await sync.SyncAsync(CancellationToken.None));

            var composite = new CompositeLevelDataProvider(sync, new BuiltInLevelDataProvider(builtInDir));
            LevelManifest active = await composite.GetManifestAsync(CancellationToken.None);
            Assert.AreEqual(2, active.contentVersion);
            Assert.AreEqual(builtInLevel, await composite.LoadLevelJsonAsync("lvl_1", CancellationToken.None));
        });

        [UnityTest]
        public IEnumerator LevelFlowController_SynchronousCompletionInStartAndRestart_TransitionsToCompleted() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var session = new ImmediateCompleteSession();
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);
            Assert.AreEqual(1, save.State.levelStats["lvl_0"].wins);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(2, save.State.levelStats["lvl_0"].wins);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_LoadOrRestartFailure_ResetsStateAndDisposesHalfLoadedSession() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();

            var failingLoadSession = new FailingSession(throwOnLoad: true, throwOnRestart: false);
            await using var loadController = new LevelFlowController(
                dataProvider,
                new SingleSessionFactory(failingLoadSession),
                save,
                analytics,
                bus);

            bool loadThrew = false;
            try
            {
                await loadController.StartCurrentLevelAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                loadThrew = true;
            }

            Assert.IsTrue(loadThrew);
            Assert.AreEqual(LevelFlowState.Idle, loadController.State);
            Assert.IsNull(loadController.CurrentSession);
            Assert.AreEqual(1, failingLoadSession.DisposeCount);

            var failingRestartSession = new FailingSession(throwOnLoad: false, throwOnRestart: true);
            await using var restartController = new LevelFlowController(
                dataProvider,
                new SingleSessionFactory(failingRestartSession),
                save,
                analytics,
                bus);

            await restartController.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, restartController.State);

            bool restartThrew = false;
            try
            {
                await restartController.RestartAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                restartThrew = true;
            }

            Assert.IsTrue(restartThrew);
            Assert.AreEqual(LevelFlowState.Idle, restartController.State);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_DeclineReviveAsync_StillSavesWhenLevelFinishedCancelsCallerToken() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var session = new FakeRevivableBoosterSession { CanRevive = true };
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus);
            await controller.StartCurrentLevelAsync(CancellationToken.None);

            using var callerCts = new CancellationTokenSource();
            controller.LevelFinished += (_, __) => callerCts.Cancel();

            session.TriggerComplete(new LevelOutcome(false, 2, 4f));
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);

            int savesBefore = save.SaveCount;
            await controller.DeclineReviveAsync(callerCts.Token);

            Assert.IsTrue(callerCts.IsCancellationRequested);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(savesBefore + 1, save.SaveCount);
            Assert.AreEqual(SaveReason.LevelLose, save.LastSaveReason);
        });

        [UnityTest]
        public IEnumerator CompositeLevelDataProvider_UsesValidCachedManifestWhenBuiltInThrowsFileNotFound() => UniTask.ToCoroutine(async () =>
        {
            string cacheDir = Path.Combine(_tempDir, "CacheOnly");
            const string remoteLevel = "{\"source\":\"remote_only\"}";
            string remoteHash = LevelManifestDiffer.ComputeHash(remoteLevel);
            string remoteManifest = $"{{\"schemaVersion\":1,\"contentVersion\":3,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{remoteHash}\"}}]}}";

            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");
            var client = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", remoteManifest },
                { "https://cdn.example.com/levels/lvl_1.json", remoteLevel }
            });

            var sync = new RemoteLevelSyncService(config, client, cacheDir, "1.0.0");
            Assert.IsTrue(await sync.SyncAsync(CancellationToken.None));

            var composite = new CompositeLevelDataProvider(sync, new ThrowingBuiltInProvider());
            LevelManifest manifest = await composite.GetManifestAsync(CancellationToken.None);
            Assert.AreEqual(3, manifest.contentVersion);
            Assert.AreEqual(remoteLevel, await composite.LoadLevelJsonAsync("lvl_1", CancellationToken.None));
        });

        [UnityTest]
        public IEnumerator RemoteLevelSyncService_DeduplicatesDuplicateFilesRejectsHashConflictsAndInvalidatesDeletedCache() => UniTask.ToCoroutine(async () =>
        {
            string cacheDir = Path.Combine(_tempDir, "DuplicateFileCache");
            const string sharedLevel = "{\"shared\":true}";
            string validHash = LevelManifestDiffer.ComputeHash(sharedLevel);
            string duplicateManifest = $"{{\"schemaVersion\":1,\"contentVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"shared.json\",\"hash\":\"{validHash}\"}},{{\"id\":\"lvl_2\",\"index\":1,\"file\":\"shared.json\",\"hash\":\"{validHash}\"}}]}}";

            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");
            var dedupClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", duplicateManifest },
                { "https://cdn.example.com/levels/shared.json", sharedLevel }
            });

            var sync = new RemoteLevelSyncService(config, dedupClient, cacheDir, "1.0.0");
            Assert.IsTrue(await sync.SyncAsync(CancellationToken.None));
            Assert.AreEqual(1, dedupClient.GetRequestCount("https://cdn.example.com/levels/shared.json"));
            Assert.AreEqual(sharedLevel, sync.TryReadCachedLevelJson("shared.json"));

            string conflictManifest = $"{{\"schemaVersion\":1,\"contentVersion\":2,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"shared.json\",\"hash\":\"{validHash}\"}},{{\"id\":\"lvl_2\",\"index\":1,\"file\":\"shared.json\",\"hash\":\"deadbeef\"}}]}}";
            var conflictClient = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", conflictManifest },
                { "https://cdn.example.com/levels/shared.json", sharedLevel }
            });

            var conflictSync = new RemoteLevelSyncService(config, conflictClient, cacheDir, "1.0.0");
            Assert.IsFalse(await conflictSync.SyncAsync(CancellationToken.None));
            Assert.AreEqual(1, sync.TryReadCachedManifest().contentVersion);

            File.Delete(Path.Combine(cacheDir, "levels_manifest.json"));
            Assert.IsNull(sync.TryReadCachedManifest());
        });

        [UnityTest]
        public IEnumerator LevelFlowController_StartLevelThrows_DetachesDisposesSessionAndResetsToIdle() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();

            var failingStartSession = new FailingSession(throwOnLoad: false, throwOnRestart: false, throwOnStart: true);
            await using var controller = new LevelFlowController(
                dataProvider,
                new SingleSessionFactory(failingStartSession),
                save,
                analytics,
                bus);

            bool threw = false;
            try
            {
                await controller.StartCurrentLevelAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }

            Assert.IsTrue(threw);
            Assert.AreEqual(LevelFlowState.Idle, controller.State);
            Assert.IsNull(controller.CurrentSession);
            Assert.AreEqual(1, failingStartSession.DisposeCount);
            Assert.IsFalse(failingStartSession.HasCompletedSubscribers);

            failingStartSession.TriggerComplete(new LevelOutcome(true, 1, 1f));
            Assert.AreEqual(LevelFlowState.Idle, controller.State);
            Assert.AreEqual(0, save.State.currentLevelIndex);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_ReentrantRestartFromLevelFinishedOnSyncComplete_ExecutesCleanly() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();

            var session = new ImmediateCompleteSession(autoCompleteCount: 1);
            await using var controller = new LevelFlowController(
                dataProvider,
                new SingleSessionFactory(session),
                save,
                analytics,
                bus);

            UniTask restartTask = UniTask.CompletedTask;
            int finishedCount = 0;
            controller.LevelFinished += (_, __) =>
            {
                finishedCount++;
                restartTask = controller.RestartAsync(CancellationToken.None);
            };

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            await restartTask;

            Assert.AreEqual(1, finishedCount);
            Assert.AreEqual(1, session.RestartCount);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual(2, save.State.levelStats["lvl_0"].attempts);
            Assert.AreEqual(1, save.State.levelStats["lvl_0"].wins);
        });

        [UnityTest]
        public IEnumerator CompositeLevelDataProvider_NullBuiltInAndMissingCacheLevel_ThrowsFileNotFound() => UniTask.ToCoroutine(async () =>
        {
            string cacheDir = Path.Combine(_tempDir, "NullBuiltInCache");
            const string remoteLevel = "{\"id\":\"lvl_1\"}";
            string validHash = LevelManifestDiffer.ComputeHash(remoteLevel);
            string remoteManifest = $"{{\"schemaVersion\":1,\"contentVersion\":1,\"minClientVersion\":\"0.1.0\",\"levels\":[{{\"id\":\"lvl_1\",\"index\":0,\"file\":\"lvl_1.json\",\"hash\":\"{validHash}\"}}]}}";

            LevelConfig config = CreateLevelConfig("https://cdn.example.com/levels/levels_manifest.json");
            var client = new StubHttpClient(new Dictionary<string, string>
            {
                { "https://cdn.example.com/levels/levels_manifest.json", remoteManifest },
                { "https://cdn.example.com/levels/lvl_1.json", remoteLevel }
            });

            var sync = new RemoteLevelSyncService(config, client, cacheDir, "1.0.0");
            Assert.IsTrue(await sync.SyncAsync(CancellationToken.None));

            var composite = new CompositeLevelDataProvider(sync, null);
            bool threwFileNotFound = false;
            try
            {
                await composite.LoadLevelJsonAsync("lvl_missing", CancellationToken.None);
            }
            catch (FileNotFoundException)
            {
                threwFileNotFound = true;
            }

            Assert.IsTrue(threwFileNotFound);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_ReentrantStartFromLevelCompletedMessage_KeepsNewLevelPlayingAndDeliversOriginalDescriptor() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" },
                    new LevelDescriptor { id = "lvl_1", index = 1, file = "lvl_1.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var session = new FakeRevivableBoosterSession { CanRevive = false };
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus);
            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual("lvl_0", controller.CurrentDescriptor.id);

            LevelFlowState stateAtMessage = LevelFlowState.Idle;
            string completedMessageLevelId = null;
            UniTask reentrantStartTask = UniTask.CompletedTask;
            using IDisposable sub = bus.Subscribe<LevelCompletedMessage>(msg =>
            {
                stateAtMessage = controller.State;
                completedMessageLevelId = msg.LevelId;
                reentrantStartTask = controller.StartCurrentLevelAsync(CancellationToken.None);
            });

            int finishedCount = 0;
            LevelDescriptor finishedDescriptor = null;
            controller.LevelFinished += (descriptor, _) =>
            {
                finishedCount++;
                finishedDescriptor = descriptor;
            };

            session.TriggerComplete(new LevelOutcome(true, 4, 8f));
            await reentrantStartTask;

            Assert.AreEqual(LevelFlowState.Completed, stateAtMessage);
            Assert.AreEqual("lvl_0", completedMessageLevelId);
            Assert.AreEqual(1, finishedCount);
            Assert.IsNotNull(finishedDescriptor);
            Assert.AreEqual("lvl_0", finishedDescriptor.id);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.IsNotNull(controller.CurrentDescriptor);
            Assert.AreEqual("lvl_1", controller.CurrentDescriptor.id);
            Assert.AreEqual(1, controller.CurrentLevelIndex);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_DisposeInsideLoadingStateChangedDuringRestart_SkipsSessionRestart() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var session = new ImmediateCompleteSession(autoCompleteCount: 0);

            var controller = new LevelFlowController(dataProvider, new SingleSessionFactory(session), save, analytics, bus);
            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            controller.StateChanged += state =>
            {
                if (state == LevelFlowState.Loading)
                {
                    controller.Dispose();
                }
            };

            await controller.RestartAsync(CancellationToken.None);

            Assert.AreEqual(0, session.RestartCount);
            Assert.AreEqual(LevelFlowState.Idle, controller.State);
            Assert.IsNull(controller.CurrentSession);
        });

        [UnityTest]
        public IEnumerator LevelFlowController_CommitWinAsync_StillPersistsSaveWhenLevelCompletedSubscriberThrows() => UniTask.ToCoroutine(async () =>
        {
            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" }
                }
            };
            var dataProvider = new MemoryLevelDataProvider(manifest);
            var save = new MemorySaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var session = new FakeRevivableBoosterSession { CanRevive = false };
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(dataProvider, factory, save, analytics, bus);
            await controller.StartCurrentLevelAsync(CancellationToken.None);

            bool subscriberInvoked = false;
            using IDisposable sub = bus.Subscribe<LevelCompletedMessage>(_ =>
            {
                subscriberInvoked = true;
                throw new InvalidOperationException("level_completed_subscriber_failed");
            });

            LogAssert.Expect(LogType.Exception, new Regex("level_completed_subscriber_failed"));
            session.TriggerComplete(new LevelOutcome(true, 4, 8f));

            Assert.IsTrue(subscriberInvoked);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);
            Assert.AreEqual(1, save.State.levelStats["lvl_0"].wins);
            Assert.AreEqual(1, save.SaveCount);
            Assert.AreEqual(SaveReason.LevelWin, save.LastSaveReason);
        });

        private LevelConfig CreateLevelConfig(string url)
        {
            LevelConfig config = ScriptableObject.CreateInstance<LevelConfig>();
            _createdObjects.Add(config);
            config.remoteManifestUrl = url;
            config.syncTimeoutSeconds = 2f;
            return config;
        }

        private static bool HasEvent(AnalyticsService analytics, string eventName)
        {
            for (int i = 0; i < analytics.RecentEvents.Count; i++)
            {
                if (analytics.RecentEvents[i].EventName == eventName)
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class StubHttpClient : ILevelHttpClient
        {
            private readonly Dictionary<string, string> _responses;
            private readonly Dictionary<string, int> _requestCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            private readonly bool _shouldThrow;

            public StubHttpClient(Dictionary<string, string> responses = null, bool shouldThrow = false)
            {
                _responses = responses ?? new Dictionary<string, string>();
                _shouldThrow = shouldThrow;
            }

            public int GetRequestCount(string url)
            {
                return _requestCounts.TryGetValue(url, out int count) ? count : 0;
            }

            public UniTask<string> GetTextAsync(string url, float timeoutSeconds, CancellationToken ct)
            {
                _requestCounts.TryGetValue(url, out int count);
                _requestCounts[url] = count + 1;

                if (_shouldThrow || !_responses.TryGetValue(url, out string body))
                {
                    throw new IOException("Offline or missing URL: " + url);
                }

                return UniTask.FromResult(body);
            }
        }

        private sealed class ThrowingBuiltInProvider : ILevelDataProvider
        {
            public UniTask<LevelManifest> GetManifestAsync(CancellationToken ct)
            {
                throw new FileNotFoundException("Built-in manifest missing.");
            }

            public UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct)
            {
                throw new FileNotFoundException("Built-in level missing.");
            }
        }

        private sealed class ImmediateCompleteSession : ILevelSession
        {
            private int _remainingAutoCompletes;

            public int RestartCount { get; private set; }
            public event Action<LevelOutcome> Completed;

            public ImmediateCompleteSession(int autoCompleteCount = int.MaxValue)
            {
                _remainingAutoCompletes = autoCompleteCount;
            }

            public UniTask LoadAsync(LevelContext context, CancellationToken ct) => UniTask.CompletedTask;

            public void StartLevel()
            {
                if (_remainingAutoCompletes > 0)
                {
                    _remainingAutoCompletes--;
                    Completed?.Invoke(new LevelOutcome(true, 1, 1f));
                }
            }

            public void Pause() { }
            public void Resume() { }

            public UniTask RestartAsync(CancellationToken ct)
            {
                RestartCount++;
                if (_remainingAutoCompletes > 0)
                {
                    _remainingAutoCompletes--;
                    Completed?.Invoke(new LevelOutcome(true, 2, 1f));
                }

                return UniTask.CompletedTask;
            }

            public ValueTask DisposeAsync() => default;
        }

        private sealed class FailingSession : ILevelSession
        {
            private readonly bool _throwOnLoad;
            private readonly bool _throwOnRestart;
            private readonly bool _throwOnStart;

            public int DisposeCount { get; private set; }
            public bool HasCompletedSubscribers => Completed != null;
            public event Action<LevelOutcome> Completed;

            public FailingSession(bool throwOnLoad, bool throwOnRestart, bool throwOnStart = false)
            {
                _throwOnLoad = throwOnLoad;
                _throwOnRestart = throwOnRestart;
                _throwOnStart = throwOnStart;
            }

            public UniTask LoadAsync(LevelContext context, CancellationToken ct)
            {
                if (_throwOnLoad)
                {
                    throw new InvalidOperationException("load_failed");
                }

                return UniTask.CompletedTask;
            }

            public void StartLevel()
            {
                if (_throwOnStart)
                {
                    throw new InvalidOperationException("start_failed");
                }
            }

            public void Pause() { }
            public void Resume() { }

            public UniTask RestartAsync(CancellationToken ct)
            {
                if (_throwOnRestart)
                {
                    throw new InvalidOperationException("restart_failed");
                }

                return UniTask.CompletedTask;
            }

            public void TriggerComplete(LevelOutcome outcome)
            {
                Completed?.Invoke(outcome);
            }

            public ValueTask DisposeAsync()
            {
                DisposeCount++;
                return default;
            }
        }

        private sealed class MemoryLevelDataProvider : ILevelDataProvider
        {
            private readonly LevelManifest _manifest;

            public MemoryLevelDataProvider(LevelManifest manifest)
            {
                _manifest = manifest;
            }

            public UniTask<LevelManifest> GetManifestAsync(CancellationToken ct) => UniTask.FromResult(_manifest);
            public UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct) => UniTask.FromResult("{\"id\":\"" + levelId + "\"}");
        }

        private sealed class SingleSessionFactory : IGameplayFactory
        {
            private readonly ILevelSession _session;

            public SingleSessionFactory(ILevelSession session)
            {
                _session = session;
            }

            public UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor descriptor, CancellationToken ct) => UniTask.FromResult(_session);
        }

        private sealed class FakeRevivableBoosterSession : ILevelSession, IRevivable, IBoosterHandler
        {
            public bool CanRevive { get; set; }
            public event Action<LevelOutcome> Completed;

            public UniTask LoadAsync(LevelContext context, CancellationToken ct) => UniTask.CompletedTask;
            public void StartLevel() { }
            public void Pause() { }
            public void Resume() { }
            public UniTask RestartAsync(CancellationToken ct) => UniTask.CompletedTask;
            public UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct) => UniTask.FromResult(CanRevive);
            public bool CanUseBooster(string boosterId) => !string.IsNullOrEmpty(boosterId);
            public UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct) => UniTask.FromResult(true);
            public ValueTask DisposeAsync() => default;

            public void TriggerComplete(LevelOutcome outcome)
            {
                Completed?.Invoke(outcome);
            }
        }

        private sealed class DeferredRevivableBoosterSession : ILevelSession, IRevivable, IBoosterHandler
        {
            private UniTaskCompletionSource<bool> _boosterTcs;
            private UniTaskCompletionSource<bool> _reviveTcs;

            public bool CanRevive { get; set; }
            public int BoosterCallCount { get; private set; }
            public int ReviveCallCount { get; private set; }
            public int DisposeCount { get; private set; }
            public ReviveContext LastReviveContext { get; private set; }
            public event Action<LevelOutcome> Completed;

            public UniTask LoadAsync(LevelContext context, CancellationToken ct) => UniTask.CompletedTask;
            public void StartLevel() { }
            public void Pause() { }
            public void Resume() { }
            public UniTask RestartAsync(CancellationToken ct) => UniTask.CompletedTask;
            public bool CanUseBooster(string boosterId) => !string.IsNullOrEmpty(boosterId);

            public UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct)
            {
                BoosterCallCount++;
                _boosterTcs = new UniTaskCompletionSource<bool>();
                return _boosterTcs.Task;
            }

            public UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct)
            {
                ReviveCallCount++;
                LastReviveContext = context;
                _reviveTcs = new UniTaskCompletionSource<bool>();
                return _reviveTcs.Task;
            }

            public void CompletePendingBooster(bool result)
            {
                _boosterTcs?.TrySetResult(result);
            }

            public void CompletePendingRevive(bool result)
            {
                _reviveTcs?.TrySetResult(result);
            }

            public ValueTask DisposeAsync()
            {
                DisposeCount++;
                return default;
            }

            public void TriggerComplete(LevelOutcome outcome)
            {
                Completed?.Invoke(outcome);
            }
        }

        private sealed class MemorySaveService : ISaveService
        {
            private int _batchDepth;
            private bool _batchHasPendingSave;
            private SaveReason _batchPendingReason;

            public bool IsLoaded => true;
            public PlayerSaveState State { get; private set; } = new PlayerSaveState();
            public SaveReason LastSaveReason { get; private set; }
            public int SaveCount { get; private set; }
            public event Action StateReloaded;

            public UniTask LoadAsync(CancellationToken ct)
            {
                StateReloaded?.Invoke();
                return UniTask.CompletedTask;
            }

            public UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct)
            {
                ct.ThrowIfCancellationRequested();
                if (_batchDepth > 0)
                {
                    _batchHasPendingSave = true;
                    _batchPendingReason = reason;
                    return UniTask.FromResult(true);
                }

                LastSaveReason = reason;
                SaveCount++;
                return UniTask.FromResult(true);
            }

            public bool SaveImmediate(SaveReason reason)
            {
                LastSaveReason = reason;
                SaveCount++;
                return true;
            }

            public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true)
            {
                _batchDepth++;
                return new BatchScope(this, autoSaveOnDispose);
            }

            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }

            public void WipeAll()
            {
                State = new PlayerSaveState();
                StateReloaded?.Invoke();
            }

            private void EndSaveBatch(bool autoSaveOnDispose)
            {
                _batchDepth--;
                if (_batchDepth == 0 && autoSaveOnDispose && _batchHasPendingSave)
                {
                    _batchHasPendingSave = false;
                    LastSaveReason = _batchPendingReason;
                    SaveCount++;
                }
            }

            private sealed class BatchScope : IDisposable
            {
                private MemorySaveService _owner;
                private readonly bool _autoSave;

                public BatchScope(MemorySaveService owner, bool autoSave)
                {
                    _owner = owner;
                    _autoSave = autoSave;
                }

                public void Dispose()
                {
                    MemorySaveService owner = Interlocked.Exchange(ref _owner, null);
                    owner?.EndSaveBatch(_autoSave);
                }
            }
        }
    }
}
