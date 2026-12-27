using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class ReactiveAndBootTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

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
        }

        [Test]
        public void ObservableProperty_Subscribe_ReplaysCurrentValueImmediately()
        {
            using var prop = new ObservableProperty<int>(42);
            int received = -1;
            int callCount = 0;

            using IDisposable sub = prop.Subscribe(v =>
            {
                received = v;
                callCount++;
            });

            Assert.AreEqual(42, received);
            Assert.AreEqual(1, callCount);
        }

        [Test]
        public void ObservableProperty_SubscribeWithoutImmediate_WaitsForChange()
        {
            using var prop = new ObservableProperty<int>(10);
            int callCount = 0;

            using IDisposable sub = prop.Subscribe(_ => callCount++, notifyImmediately: false);

            Assert.AreEqual(0, callCount);
            prop.SetValue(15);
            Assert.AreEqual(1, callCount);
        }

        [Test]
        public void ObservableProperty_SetValue_DeduplicatesEqualValue()
        {
            using var prop = new ObservableProperty<string>("alpha");
            int callCount = 0;

            using IDisposable sub = prop.Subscribe(_ => callCount++, notifyImmediately: false);

            prop.SetValue("alpha");
            Assert.AreEqual(0, callCount);

            prop.SetValue("beta");
            prop.SetValue("beta");
            Assert.AreEqual(1, callCount);
            Assert.AreEqual("beta", prop.Value);
        }

        [Test]
        public void ObservableProperty_Unsubscribe_StopsReceivingNotifications()
        {
            using var prop = new ObservableProperty<int>(1);
            int lastValue = 0;

            IDisposable sub = prop.Subscribe(v => lastValue = v);
            prop.SetValue(2);
            Assert.AreEqual(2, lastValue);

            sub.Dispose();
            prop.SetValue(3);
            Assert.AreEqual(2, lastValue);
        }

        [Test]
        public void ObservableProperty_ReentrantSetValue_AbortsStaleOuterNotification()
        {
            using var prop = new ObservableProperty<int>(0);
            var secondListenerValues = new List<int>();

            using IDisposable first = prop.Subscribe(v =>
            {
                if (v == 1)
                {
                    prop.SetValue(2);
                }
            }, notifyImmediately: false);

            using IDisposable second = prop.Subscribe(v => secondListenerValues.Add(v), notifyImmediately: false);

            prop.SetValue(1);

            CollectionAssert.AreEqual(new[] { 2 }, secondListenerValues);
            Assert.AreEqual(2, prop.Value);
        }

        [Test]
        public void ObservableProperty_ImmediateSubscribeThrows_UnsubscribesListener()
        {
            using var prop = new ObservableProperty<int>(5);
            int calls = 0;

            Assert.Throws<InvalidOperationException>(() =>
            {
                prop.Subscribe(_ =>
                {
                    calls++;
                    throw new InvalidOperationException("boom");
                }, notifyImmediately: true);
            });

            prop.SetValue(10);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void MessageBus_UnsubscribeDuringPublish_SkipsRemovedHandler()
        {
            using var bus = new MessageBus();
            IDisposable secondSub = null;
            int secondCalls = 0;

            using IDisposable firstSub = bus.Subscribe<TestMessage>(_ => secondSub?.Dispose());
            secondSub = bus.Subscribe<TestMessage>(_ => secondCalls++);

            bus.Publish(new TestMessage(1));

            Assert.AreEqual(0, secondCalls);
        }

        [Test]
        public void HomeScope_NullPopupPriorityConfig_ResolvesHomePopupQueue()
        {
            var go = new GameObject("TestHomeScope");
            _createdObjects.Add(go);
            HomeScope scope = go.AddComponent<HomeScope>();
            scope.Build();

            try
            {
                HomePopupQueue queue = scope.Container.Resolve<HomePopupQueue>();
                Assert.IsNotNull(queue);
                Assert.IsTrue(queue.Enqueue("daily", _ => UniTask.CompletedTask));
                Assert.AreEqual(1, queue.PendingCount);
            }
            finally
            {
                scope.DisposeCore();
            }
        }

        [Test]
        public void MessageBus_PublishSubscribeAndDispose_WorksCorrectly()
        {
            using var bus = new MessageBus();
            var received = new List<int>();

            IDisposable sub = bus.Subscribe<TestMessage>(m => received.Add(m.Value));
            bus.Publish(new TestMessage(7));
            bus.Publish(new TestMessage(9));

            Assert.AreEqual(2, received.Count);
            Assert.AreEqual(7, received[0]);
            Assert.AreEqual(9, received[1]);

            sub.Dispose();
            bus.Publish(new TestMessage(11));
            Assert.AreEqual(2, received.Count);

            bus.Dispose();
            bus.Subscribe<TestMessage>(m => received.Add(m.Value));
            bus.Publish(new TestMessage(13));
            Assert.AreEqual(2, received.Count);
        }

        [UnityTest]
        public IEnumerator BootRunner_Stage1_RunsSequentiallyInOrder() => UniTask.ToCoroutine(async () =>
        {
            var log = new List<string>();
            var tasks = new IBootTask[]
            {
                new RecordingBootTask(BootStage.LocalCritical, 20, "second", log),
                new RecordingBootTask(BootStage.LocalCritical, 10, "first", log),
                new RecordingBootTask(BootStage.LocalCritical, 30, "third", log)
            };

            BootConfig config = CreateBootConfig(0.2f, false, "Home", "Gameplay");
            var navigator = new FakeSceneNavigator();
            using var runner = new BootRunner(tasks, navigator, config);

            await runner.RunAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "first", "second", "third" }, log);
            Assert.IsTrue(runner.IsCompleted.Value);
            Assert.AreEqual(1f, runner.Progress.Value, 0.001f);
            Assert.AreEqual("Home", navigator.CurrentSceneName);
        });

        [UnityTest]
        public IEnumerator BootRunner_Stage2_ParallelTimeoutDoesNotBlockBoot() => UniTask.ToCoroutine(async () =>
        {
            bool fastFinished = false;
            bool slowWasCanceled = false;

            var tasks = new IBootTask[]
            {
                new DelegateBootTask(BootStage.NetworkAndSdk, 1, _ =>
                {
                    fastFinished = true;
                    return UniTask.CompletedTask;
                }),
                new DelegateBootTask(BootStage.NetworkAndSdk, 2, async ct =>
                {
                    try
                    {
                        await UniTask.Delay(TimeSpan.FromSeconds(10), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, ct);
                    }
                    catch (OperationCanceledException)
                    {
                        slowWasCanceled = true;
                        throw;
                    }
                })
            };

            BootConfig config = CreateBootConfig(0.15f, false, "Home", "Gameplay");
            var navigator = new FakeSceneNavigator();
            using var runner = new BootRunner(tasks, navigator, config);

            await runner.RunAsync(CancellationToken.None);

            Assert.IsTrue(fastFinished);
            Assert.IsTrue(slowWasCanceled);
            Assert.IsTrue(runner.IsCompleted.Value);
            Assert.AreEqual("Home", navigator.CurrentSceneName);
        });

        [UnityTest]
        public IEnumerator BootRunner_Stage3_RoutesFirstTimeVsReturningPlayer() => UniTask.ToCoroutine(async () =>
        {
            BootConfig config = CreateBootConfig(0.2f, true, "Home", "Gameplay");

            var firstTimeSave = new StubSaveService(isLoaded: true, currentLevelIndex: 0);
            var firstTimeNav = new FakeSceneNavigator();
            using var firstTimeRunner = new BootRunner(Array.Empty<IBootTask>(), firstTimeNav, config, firstTimeSave);

            await firstTimeRunner.RunAsync(CancellationToken.None);
            Assert.AreEqual("Gameplay", firstTimeRunner.ResolvedNextScene);
            Assert.AreEqual("Gameplay", firstTimeNav.CurrentSceneName);

            var returningSave = new StubSaveService(isLoaded: true, currentLevelIndex: 3);
            var returningNav = new FakeSceneNavigator();
            using var returningRunner = new BootRunner(Array.Empty<IBootTask>(), returningNav, config, returningSave);

            await returningRunner.RunAsync(CancellationToken.None);
            Assert.AreEqual("Home", returningRunner.ResolvedNextScene);
            Assert.AreEqual("Home", returningNav.CurrentSceneName);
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

        private readonly struct TestMessage
        {
            public readonly int Value;

            public TestMessage(int value)
            {
                Value = value;
            }
        }

        private sealed class RecordingBootTask : IBootTask
        {
            private readonly string _name;
            private readonly List<string> _log;

            public BootStage Stage { get; }
            public int Order { get; }

            public RecordingBootTask(BootStage stage, int order, string name, List<string> log)
            {
                Stage = stage;
                Order = order;
                _name = name;
                _log = log;
            }

            public async UniTask ExecuteAsync(CancellationToken ct)
            {
                await UniTask.Yield(ct);
                _log.Add(_name);
            }
        }

        private sealed class DelegateBootTask : IBootTask
        {
            private readonly Func<CancellationToken, UniTask> _action;

            public BootStage Stage { get; }
            public int Order { get; }

            public DelegateBootTask(BootStage stage, int order, Func<CancellationToken, UniTask> action)
            {
                Stage = stage;
                Order = order;
                _action = action;
            }

            public UniTask ExecuteAsync(CancellationToken ct)
            {
                return _action(ct);
            }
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
            public bool IsLoaded { get; }
            public PlayerSaveState State { get; }
            public event Action StateReloaded { add { } remove { } }

            public StubSaveService(bool isLoaded, int currentLevelIndex)
            {
                IsLoaded = isLoaded;
                State = new PlayerSaveState { currentLevelIndex = currentLevelIndex };
            }

            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;
            public UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct) => UniTask.FromResult(true);
            public bool SaveImmediate(SaveReason reason) => true;
            public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true) => new DummyDisposable();
            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }
            public void WipeAll() { }

            private sealed class DummyDisposable : IDisposable
            {
                public void Dispose() { }
            }
        }
    }
}
