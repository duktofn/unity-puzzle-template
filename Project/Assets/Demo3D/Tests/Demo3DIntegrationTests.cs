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

namespace PuzzleKit.Demo3D.Tests
{
    public sealed class Demo3DIntegrationTests
    {
        private string _tempDir;
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "PuzzleKitDemo3DTests_" + Guid.NewGuid().ToString("N"));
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
            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo3D/Levels"));
            var factory = new Demo3DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual("demo3d_001", controller.CurrentDescriptor.id);

            var session = (Demo3DLevelSession)controller.CurrentSession;
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(1, 2));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.IsTrue(session.Board.IsWon);

            await UniTask.WaitUntil(() => winSaved);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);
            Assert.AreEqual(1, save.State.levelStats["demo3d_001"].wins);
            Assert.IsTrue(HasAnalyticsEvent(analytics, "level_start"));
            Assert.IsTrue(HasAnalyticsEvent(analytics, "level_complete"));

            using var verifier = new JsonSaveService(_tempDir, saveConfig);
            await verifier.LoadAsync(CancellationToken.None);
            Assert.AreEqual(1, verifier.State.currentLevelIndex);
            Assert.AreEqual(1, verifier.State.levelStats["demo3d_001"].wins);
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
            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo3D/Levels"));
            var factory = new Demo3DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            var session = (Demo3DLevelSession)controller.CurrentSession;

            ExhaustInitialEightMovesWithoutWinning(session);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            Assert.IsFalse(HasAnalyticsEvent(analytics, "level_fail"));

            bool revived = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsTrue(revived);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual(11, session.Board.MaxMoves);

            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            await UniTask.WaitUntil(() => loseSaveCount == 1);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, CountAnalyticsEvents(analytics, "level_fail"));
            Assert.AreEqual(1, save.State.levelStats["demo3d_001"].fails);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            ExhaustInitialEightMovesWithoutWinning(session);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);
            Assert.AreEqual(1, CountAnalyticsEvents(analytics, "level_fail"));

            await controller.DeclineReviveAsync(CancellationToken.None);
            await UniTask.WaitUntil(() => loseSaveCount == 2);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(2, CountAnalyticsEvents(analytics, "level_fail"));
            Assert.AreEqual(2, save.State.levelStats["demo3d_001"].fails);
        });

        [UnityTest]
        public IEnumerator Level001_UndoAndExtraStackBoosters_UpdateBoardDecrementInventoryAndEmitAnalytics() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            inventory.Add(Demo3DLevelSession.UndoBoosterId, 2, "test_grant");
            inventory.Add(Demo3DLevelSession.ExtraStackBoosterId, 2, "test_grant");

            var provider = new BuiltInLevelDataProvider(Path.Combine(Application.dataPath, "Demo3D/Levels"));
            var factory = new Demo3DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            var session = (Demo3DLevelSession)controller.CurrentSession;

            Assert.AreEqual(3, session.Board.StackCount);
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.AreEqual(1, session.Board.MovesUsed);
            Assert.AreEqual(1, session.Board.GetStack(2).Count);

            bool undoUsed = await controller.TryUseBoosterAsync(Demo3DLevelSession.UndoBoosterId, CancellationToken.None);
            Assert.IsTrue(undoUsed);
            Assert.AreEqual(0, session.Board.MovesUsed);
            Assert.AreEqual(0, session.Board.GetStack(2).Count);
            Assert.AreEqual(1, inventory.GetCount(Demo3DLevelSession.UndoBoosterId));
            Assert.IsTrue(HasBoosterUsedEvent(analytics, Demo3DLevelSession.UndoBoosterId));

            bool extraStackUsed = await controller.TryUseBoosterAsync(Demo3DLevelSession.ExtraStackBoosterId, CancellationToken.None);
            Assert.IsTrue(extraStackUsed);
            Assert.AreEqual(4, session.Board.StackCount);
            Assert.AreEqual(1, inventory.GetCount(Demo3DLevelSession.ExtraStackBoosterId));
            Assert.IsTrue(HasBoosterUsedEvent(analytics, Demo3DLevelSession.ExtraStackBoosterId));

            await save.SaveAsync(SaveReason.Manual, CancellationToken.None);
        });

        [UnityTest]
        public IEnumerator Deadlock_TriggersLoseAndReviveAddsExtraStackToUnblock() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            InventoryConfig inventoryConfig = CreateSO<InventoryConfig>();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            string deadlockJson = JsonUtility.ToJson(new StackSortLevelData
            {
                stackCapacity = 3,
                maxMoves = 10,
                stacks = new List<StackColumnData>
                {
                    new StackColumnData { blocks = new List<int> { 2, 1 } },
                    new StackColumnData { blocks = new List<int> { 2, 3 } },
                    new StackColumnData { blocks = new List<int> { 1, 1, 3 } },
                    new StackColumnData { blocks = new List<int> { 2, 3 } }
                }
            });

            GameObject viewGo = new GameObject("Demo3DDeadlockView");
            _createdObjects.Add(viewGo);
            Demo3DBoardView boardView = viewGo.AddComponent<Demo3DBoardView>();

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            var provider = new InlineLevelDataProvider("demo3d_deadlock", deadlockJson);
            var factory = new Demo3DGameplayFactory(boardView);

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);
            await controller.StartCurrentLevelAsync(CancellationToken.None);

            var session = (Demo3DLevelSession)controller.CurrentSession;
            Assert.IsTrue(session.Board.HasAnyLegalMove());
            Assert.AreEqual(4, session.Board.StackCount);

            Assert.IsTrue(session.TryPlayerMove(1, 3));
            Assert.IsFalse(session.Board.HasAnyLegalMove());
            Assert.IsTrue(session.Board.IsLost);
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);

            bool revived = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsTrue(revived);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);
            Assert.AreEqual(5, session.Board.StackCount);
            Assert.IsTrue(session.Board.HasAnyLegalMove());
            Assert.IsFalse(session.Board.IsLost);
            Assert.IsTrue(session.TryPlayerMove(0, 4));
        });

        [UnityTest]
        public IEnumerator PauseAndResume_GatesPlayerMoveAndBoosters() => UniTask.ToCoroutine(async () =>
        {
            string levelJson = File.ReadAllText(Path.Combine(Application.dataPath, "Demo3D/Levels/level_001.json"));
            await using var session = new Demo3DLevelSession();

            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo3d_001" }, levelJson, 1),
                CancellationToken.None);
            session.StartLevel();

            session.Pause();
            Assert.IsFalse(session.TryPlayerMove(0, 2));
            Assert.IsFalse(session.CanUseBooster(Demo3DLevelSession.ExtraStackBoosterId));
            Assert.IsFalse(await session.TryUseBoosterAsync(Demo3DLevelSession.ExtraStackBoosterId, CancellationToken.None));
            Assert.AreEqual(0, session.Board.MovesUsed);

            session.Resume();
            Assert.IsTrue(session.CanUseBooster(Demo3DLevelSession.ExtraStackBoosterId));
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.AreEqual(1, session.Board.MovesUsed);
        });

        [UnityTest]
        public IEnumerator BoardView_RefreshReusesExistingCubesInPlaceWithoutRecreating() => UniTask.ToCoroutine(async () =>
        {
            string levelJson = File.ReadAllText(Path.Combine(Application.dataPath, "Demo3D/Levels/level_001.json"));
            GameObject viewGo = new GameObject("Demo3DBoardViewTest");
            _createdObjects.Add(viewGo);
            Demo3DBoardView boardView = viewGo.AddComponent<Demo3DBoardView>();

            await using var session = new Demo3DLevelSession(boardView);
            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo3d_001" }, levelJson, 1),
                CancellationToken.None);
            session.StartLevel();

            int initialChildCount = boardView.transform.childCount;
            Assert.AreEqual(9, initialChildCount);

            GameObject[] initialChildren = CaptureChildren(boardView.transform);

            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.IsTrue(session.TryPlayerMove(1, 0));

            Assert.AreEqual(initialChildCount, boardView.transform.childCount);
            CollectionAssert.AreEqual(initialChildren, CaptureChildren(boardView.transform));

            Assert.IsTrue(await session.TryUseBoosterAsync(Demo3DLevelSession.ExtraStackBoosterId, CancellationToken.None));
            Assert.AreEqual(initialChildCount + 1, boardView.transform.childCount);
            GameObject[] afterExtraStackChildren = CaptureChildren(boardView.transform);
            for (int i = 0; i < initialChildren.Length; i++)
            {
                Assert.AreSame(initialChildren[i], afterExtraStackChildren[i]);
            }

            Transform fourthPedestal = boardView.transform.Find("StackBase_3");
            Assert.IsNotNull(fourthPedestal);
            Assert.IsTrue(fourthPedestal.gameObject.activeSelf);

            await session.RestartAsync(CancellationToken.None);
            Assert.AreEqual(initialChildCount + 1, boardView.transform.childCount);
            Assert.IsFalse(fourthPedestal.gameObject.activeSelf);
        });

        [UnityTest]
        public IEnumerator AlreadySolvedLevel_StartLevelCompletesImmediatelyAndBoostersSnapshotIsIsolated() => UniTask.ToCoroutine(async () =>
        {
            string solvedJson = JsonUtility.ToJson(new StackSortLevelData
            {
                stackCapacity = 3,
                maxMoves = 5,
                stacks = new List<StackColumnData>
                {
                    new StackColumnData { blocks = new List<int> { 1, 1, 1 } },
                    new StackColumnData { blocks = new List<int> { 2, 2, 2 } },
                    new StackColumnData { blocks = new List<int>() }
                }
            });

            await using var session = new Demo3DLevelSession();
            LevelOutcome? outcome = null;
            session.Completed += o => outcome = o;

            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo3d_solved" }, solvedJson, 1),
                CancellationToken.None);
            session.StartLevel();

            Assert.IsTrue(outcome.HasValue);
            Assert.IsTrue(outcome.Value.IsWin);
            Assert.AreEqual(0, outcome.Value.Moves);
            Assert.IsNull(outcome.Value.BoostersUsed);

            string level001Json = File.ReadAllText(Path.Combine(Application.dataPath, "Demo3D/Levels/level_001.json"));
            outcome = null;
            await session.LoadAsync(
                new LevelContext(new LevelDescriptor { id = "demo3d_001" }, level001Json, 1),
                CancellationToken.None);
            session.StartLevel();

            Assert.IsTrue(await session.TryUseBoosterAsync(Demo3DLevelSession.ExtraStackBoosterId, CancellationToken.None));
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(1, 2));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(0, 2));

            Assert.IsTrue(outcome.HasValue);
            Assert.IsNotNull(outcome.Value.BoostersUsed);
            Assert.AreEqual(1, outcome.Value.BoostersUsed[Demo3DLevelSession.ExtraStackBoosterId]);

            await session.RestartAsync(CancellationToken.None);
            Assert.AreEqual(1, outcome.Value.BoostersUsed[Demo3DLevelSession.ExtraStackBoosterId]);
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

            string solvedJson = JsonUtility.ToJson(new StackSortLevelData
            {
                stackCapacity = 3,
                maxMoves = 5,
                stacks = new List<StackColumnData>
                {
                    new StackColumnData { blocks = new List<int> { 1, 1, 1 } },
                    new StackColumnData { blocks = new List<int> { 2, 2, 2 } },
                    new StackColumnData { blocks = new List<int>() }
                }
            });

            var inventory = new InventoryService(save, inventoryConfig, analytics);
            var provider = new InlineLevelDataProvider("demo3d_solved", solvedJson);
            var factory = new Demo3DGameplayFactory();

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus, inventory);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            await UniTask.WaitUntil(() => winSaveCount == 1);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            await UniTask.WaitUntil(() => winSaveCount == 2);
        });

        private static GameObject[] CaptureChildren(Transform parent)
        {
            GameObject[] children = new GameObject[parent.childCount];
            for (int i = 0; i < children.Length; i++)
            {
                children[i] = parent.GetChild(i).gameObject;
            }

            return children;
        }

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

        private static void ExhaustInitialEightMovesWithoutWinning(Demo3DLevelSession session)
        {
            Assert.IsTrue(session.TryPlayerMove(0, 2));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(1, 2));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
            Assert.IsTrue(session.TryPlayerMove(1, 0));
            Assert.IsTrue(session.TryPlayerMove(0, 1));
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
            config.FileName = "demo3d_test_save.json";
            config.CurrentSchemaVersion = 1;
            config.EnableObfuscation = true;
            config.ObfuscationKey = "Demo3DTestKey";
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
