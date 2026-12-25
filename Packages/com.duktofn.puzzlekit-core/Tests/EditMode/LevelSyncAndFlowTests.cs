using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
            private readonly bool _shouldThrow;

            public StubHttpClient(Dictionary<string, string> responses = null, bool shouldThrow = false)
            {
                _responses = responses ?? new Dictionary<string, string>();
                _shouldThrow = shouldThrow;
            }

            public UniTask<string> GetTextAsync(string url, float timeoutSeconds, CancellationToken ct)
            {
                if (_shouldThrow || !_responses.TryGetValue(url, out string body))
                {
                    throw new IOException("Offline or missing URL: " + url);
                }

                return UniTask.FromResult(body);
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

        private sealed class MemorySaveService : ISaveService
        {
            public bool IsLoaded => true;
            public PlayerSaveState State { get; } = new PlayerSaveState();
            public SaveReason LastSaveReason { get; private set; }

            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;

            public UniTask SaveAsync(SaveReason reason, CancellationToken ct)
            {
                LastSaveReason = reason;
                return UniTask.CompletedTask;
            }

            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }
            public void WipeAll() { }
        }
    }
}
