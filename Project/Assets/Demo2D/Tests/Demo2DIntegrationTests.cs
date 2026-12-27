using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PuzzleKit.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Demo2D.Tests
{
    public sealed class Demo2DIntegrationTests
    {
        private string _tempDir;
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "PuzzleKitDemo2DTests_" + Guid.NewGuid().ToString("N"));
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

        [UnityTest]
        public IEnumerator Level001_Win_AdvancesLevelPersistsSaveAndEmitsAnalytics() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            bool winSaved = false;
            using IDisposable saveSub = bus.Subscribe<SaveCompletedMessage>(m =>
            {
                if (m.Reason == SaveReason.LevelWin && m.Succeeded)
                {
                    winSaved = true;
                }
            });

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo2D/Levels"));
            var factory = new Demo2DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual("demo2d_001", controller.CurrentDescriptor.id);

            var session = (Demo2DLevelSession)controller.CurrentSession;
            Assert.IsTrue(session.TryPlayerToggle(1, 1));
            Assert.IsTrue(session.Board.IsWon);

            await UniTask.WaitUntil(() => winSaved);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);
            Assert.AreEqual(1, save.State.levelStats["demo2d_001"].wins);
            Assert.IsTrue(HasAnalyticsEvent(analytics, "level_start"));
            Assert.IsTrue(HasAnalyticsEvent(analytics, "level_complete"));

            using var verifier = new JsonSaveService(_tempDir, saveConfig);
            await verifier.LoadAsync(CancellationToken.None);
            Assert.AreEqual(1, verifier.State.currentLevelIndex);
            Assert.AreEqual(1, verifier.State.levelStats["demo2d_001"].wins);
        });

        [UnityTest]
        public IEnumerator Level001_LoseAcceptReviveAndDeclineRevive_CommitsLevelFailAndIncrementsFails() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            int loseSaveCount = 0;
            using IDisposable saveSub = bus.Subscribe<SaveCompletedMessage>(m =>
            {
                if (m.Reason == SaveReason.LevelLose && m.Succeeded)
                {
                    loseSaveCount++;
                }
            });

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo2D/Levels"));
            var factory = new Demo2DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            var session = (Demo2DLevelSession)controller.CurrentSession;

            ExhaustMovesWithoutWinning(session, 3);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            Assert.IsFalse(HasAnalyticsEvent(analytics, "level_fail"));

            bool revived = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsTrue(revived);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual(6, session.Board.MaxMoves);

            ExhaustMovesWithoutWinning(session, 3);
            await UniTask.WaitUntil(() => loseSaveCount == 1);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, CountAnalyticsEvents(analytics, "level_fail"));
            Assert.AreEqual(1, save.State.levelStats["demo2d_001"].fails);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            ExhaustMovesWithoutWinning(session, 3);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            Assert.AreEqual(1, CountAnalyticsEvents(analytics, "level_fail"));

            await controller.DeclineReviveAsync(CancellationToken.None);
            await UniTask.WaitUntil(() => loseSaveCount == 2);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(2, CountAnalyticsEvents(analytics, "level_fail"));
            Assert.AreEqual(2, save.State.levelStats["demo2d_001"].fails);
        });

        [UnityTest]
        public IEnumerator Level001_UndoAndHintBoosters_DecrementInventoryAndEmitAnalytics() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            inventory.Add(Demo2DLevelSession.UndoBoosterId, 2, "test_grant");
            inventory.Add(Demo2DLevelSession.HintBoosterId, 2, "test_grant");

            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo2D/Levels"));
            var factory = new Demo2DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            var session = (Demo2DLevelSession)controller.CurrentSession;

            Assert.IsTrue(session.TryPlayerToggle(0, 0));
            Assert.AreEqual(1, session.Board.MovesUsed);

            bool undoUsed = await controller.TryUseBoosterAsync(Demo2DLevelSession.UndoBoosterId, CancellationToken.None);
            Assert.IsTrue(undoUsed);
            Assert.AreEqual(0, session.Board.MovesUsed);
            Assert.AreEqual(1, inventory.GetCount(Demo2DLevelSession.UndoBoosterId));
            Assert.IsTrue(HasBoosterUsedEvent(analytics, Demo2DLevelSession.UndoBoosterId));

            int hintX = -1;
            int hintY = -1;
            session.HintSuggested += (x, y) =>
            {
                hintX = x;
                hintY = y;
            };

            bool hintUsed = await controller.TryUseBoosterAsync(Demo2DLevelSession.HintBoosterId, CancellationToken.None);
            Assert.IsTrue(hintUsed);
            Assert.AreEqual(1, hintX);
            Assert.AreEqual(1, hintY);
            Assert.AreEqual(1, inventory.GetCount(Demo2DLevelSession.HintBoosterId));
            Assert.IsTrue(HasBoosterUsedEvent(analytics, Demo2DLevelSession.HintBoosterId));

            await save.SaveAsync(SaveReason.Manual, CancellationToken.None);
        });

        [UnityTest]
        public IEnumerator FiveByFive_ExactGf2HintLastMoveWinAndBoostersSnapshotIsolation() => UniTask.ToCoroutine(async () =>
        {
            (int x, int y)[] presses = { (0, 0), (4, 0), (2, 2), (0, 4), (4, 4) };
            int[] cells = BuildLightsOutCells(5, 5, presses);
            string levelJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 5,
                height = 5,
                maxMoves = presses.Length,
                cells = cells
            });

            await using var session = new Demo2DLevelSession();
            LevelOutcome? outcome = null;
            session.Completed += o => outcome = o;

            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo2d_5x5" }, levelJson, 1),
                CancellationToken.None);
            session.StartLevel();

            Assert.IsTrue(session.Board.TrySolveMinMoves(out uint initialMask, out int initialMoves));
            Assert.AreEqual(presses.Length, initialMoves);
            Assert.AreNotEqual(0u, initialMask);

            int hintX = -1;
            int hintY = -1;
            session.HintSuggested += (x, y) =>
            {
                hintX = x;
                hintY = y;
            };

            for (int step = 0; step < presses.Length; step++)
            {
                Assert.IsTrue(await session.TryUseBoosterAsync(Demo2DLevelSession.HintBoosterId, CancellationToken.None));
                Assert.IsTrue(session.TryPlayerToggle(hintX, hintY));
            }

            Assert.IsTrue(session.Board.IsWon);
            Assert.IsFalse(session.Board.IsLost);
            Assert.IsTrue(outcome.HasValue);
            Assert.IsTrue(outcome.Value.IsWin);
            Assert.AreEqual(presses.Length, outcome.Value.Moves);
            Assert.IsNotNull(outcome.Value.BoostersUsed);
            Assert.AreEqual(presses.Length, outcome.Value.BoostersUsed[Demo2DLevelSession.HintBoosterId]);

            await session.RestartAsync(CancellationToken.None);
            Assert.AreEqual(presses.Length, outcome.Value.BoostersUsed[Demo2DLevelSession.HintBoosterId]);
        });

        [UnityTest]
        public IEnumerator PauseAndResume_GatesPlayerInputAndBoosters() => UniTask.ToCoroutine(async () =>
        {
            string levelJson = File.ReadAllText(Path.Combine(Application.dataPath, "Demo2D/Levels/level_001.json"));
            await using var session = new Demo2DLevelSession();

            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo2d_001" }, levelJson, 1),
                CancellationToken.None);
            session.StartLevel();

            session.Pause();
            Assert.IsFalse(session.TryPlayerToggle(1, 1));
            Assert.IsFalse(session.CanUseBooster(Demo2DLevelSession.HintBoosterId));
            Assert.IsFalse(await session.TryUseBoosterAsync(Demo2DLevelSession.HintBoosterId, CancellationToken.None));
            Assert.AreEqual(0, session.Board.MovesUsed);

            session.Resume();
            Assert.IsTrue(session.CanUseBooster(Demo2DLevelSession.HintBoosterId));
            Assert.IsTrue(session.TryPlayerToggle(1, 1));
            Assert.IsTrue(session.Board.IsWon);
        });

        [UnityTest]
        public IEnumerator AlreadySolvedLevel_StartLevelCompletesImmediately() => UniTask.ToCoroutine(async () =>
        {
            string solvedJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 3,
                height = 3,
                maxMoves = 3,
                cells = new int[9]
            });

            await using var session = new Demo2DLevelSession();
            LevelOutcome? outcome = null;
            session.Completed += o => outcome = o;

            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo2d_solved" }, solvedJson, 1),
                CancellationToken.None);
            session.StartLevel();

            Assert.IsTrue(outcome.HasValue);
            Assert.IsTrue(outcome.Value.IsWin);
            Assert.AreEqual(0, outcome.Value.Moves);
            Assert.IsNull(outcome.Value.BoostersUsed);
        });

        [UnityTest]
        public IEnumerator AlreadySolvedLevel_ThroughLevelFlowController_CompletesOnStartAndRestart() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            int winSaveCount = 0;
            using IDisposable saveSub = bus.Subscribe<SaveCompletedMessage>(m =>
            {
                if (m.Reason == SaveReason.LevelWin && m.Succeeded)
                {
                    winSaveCount++;
                }
            });

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            string solvedJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 3,
                height = 3,
                maxMoves = 3,
                cells = new int[9]
            });

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            var provider = new InlineLevelDataProvider("demo2d_solved", solvedJson);
            var factory = new Demo2DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            await UniTask.WaitUntil(() => winSaveCount == 1);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            await UniTask.WaitUntil(() => winSaveCount == 2);
        });

        private sealed class InlineLevelDataProvider : ILevelDataProvider
        {
            private readonly LevelManifest _manifest;
            private readonly string _json;

            public InlineLevelDataProvider(string levelId, string json)
            {
                _json = json;
                _manifest = new LevelManifest
                {
                    levels = new List<LevelDescriptor>
                    {
                        new LevelDescriptor { id = levelId, file = levelId + ".json" }
                    }
                };
            }

            public UniTask<LevelManifest> GetManifestAsync(CancellationToken ct)
            {
                return UniTask.FromResult(_manifest);
            }

            public UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct)
            {
                return UniTask.FromResult(_json);
            }
        }

        private static int[] BuildLightsOutCells(int width, int height, (int x, int y)[] presses)
        {
            int[] cells = new int[width * height];
            for (int i = 0; i < presses.Length; i++)
            {
                int px = presses[i].x;
                int py = presses[i].y;
                Flip(cells, width, height, px, py);
                Flip(cells, width, height, px - 1, py);
                Flip(cells, width, height, px + 1, py);
                Flip(cells, width, height, px, py - 1);
                Flip(cells, width, height, px, py + 1);
            }

            return cells;
        }

        private static void Flip(int[] cells, int width, int height, int x, int y)
        {
            if (x >= 0 && x < width && y >= 0 && y < height)
            {
                cells[y * width + x] ^= 1;
            }
        }

        private static void ExhaustMovesWithoutWinning(Demo2DLevelSession session, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(session.TryPlayerToggle(0, 0));
            }
        }

        private static bool HasAnalyticsEvent(AnalyticsService analytics, string eventName)
        {
            return CountAnalyticsEvents(analytics, eventName) > 0;
        }

        private static int CountAnalyticsEvents(AnalyticsService analytics, string eventName)
        {
            int count = 0;
            IReadOnlyList<AnalyticsEventRecord> events = analytics.RecentEvents;
            for (int i = 0; i < events.Count; i++)
            {
                if (string.Equals(events[i].EventName, eventName, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool HasBoosterUsedEvent(AnalyticsService analytics, string boosterId)
        {
            IReadOnlyList<AnalyticsEventRecord> events = analytics.RecentEvents;
            for (int i = 0; i < events.Count; i++)
            {
                AnalyticsEventRecord record = events[i];
                if (string.Equals(record.EventName, "booster_used", StringComparison.Ordinal)
                    && record.Parameters != null
                    && record.Parameters.TryGetValue("booster_id", out object value)
                    && string.Equals(value as string, boosterId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private SaveConfig CreateSaveConfig()
        {
            SaveConfig config = CreateSO<SaveConfig>();
            config.FileName = "demo2d_test_save.json";
            config.CurrentSchemaVersion = 1;
            config.EnableObfuscation = true;
            config.ObfuscationKey = "Demo2DTestKey";
            config.SettingsDebounceSeconds = 0f;
            return config;
        }

        private T CreateSO<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }
    }
}
