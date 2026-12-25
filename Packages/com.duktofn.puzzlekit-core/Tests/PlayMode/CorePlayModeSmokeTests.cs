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

namespace PuzzleKit.Core.Tests.PlayMode
{
    public sealed class CorePlayModeSmokeTests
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

        [UnityTest]
        public IEnumerator JsonSaveService_PersistenceRoundTrip_InPlayMode() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig();

            using (var writer = new JsonSaveService(_tempDir, config))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currentLevelIndex = 12;
                writer.State.currencies["coin"] = 750;
                writer.State.entitlements["remove_ads"] = true;
                await writer.SaveAsync(SaveReason.Manual, CancellationToken.None);
            }

            await UniTask.Yield();

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.IsTrue(reader.IsLoaded);
                Assert.AreEqual(12, reader.State.currentLevelIndex);
                Assert.AreEqual(750, reader.State.currencies["coin"]);
                Assert.IsTrue(reader.State.entitlements["remove_ads"]);
            }
        });

        [UnityTest]
        public IEnumerator LevelFlowController_WinLoseReviveRestart_EndToEndInPlayMode() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            bool winSaveCompleted = false;
            using IDisposable saveSub = bus.Subscribe<SaveCompletedMessage>(m =>
            {
                if (m.Reason == SaveReason.LevelWin && m.Succeeded)
                {
                    winSaveCompleted = true;
                }
            });

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            var manifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor { id = "lvl_0", index = 0, file = "lvl_0.json" },
                    new LevelDescriptor { id = "lvl_1", index = 1, file = "lvl_1.json" }
                }
            };
            var provider = new MemoryLevelDataProvider(manifest);
            var session = new PlayModeTestSession { CanRevive = true };
            var factory = new SingleSessionFactory(session);

            await using var controller = new LevelFlowController(provider, factory, save, analytics, bus);

            await controller.StartCurrentLevelAsync(CancellationToken.None);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            session.EmitOutcome(new LevelOutcome(false, 4, 6f));
            Assert.AreEqual(LevelFlowState.AwaitingRevive, controller.State);

            bool revived = await controller.AcceptReviveAsync("rewarded_ad", CancellationToken.None);
            Assert.IsTrue(revived);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            await controller.RestartAsync(CancellationToken.None);
            Assert.AreEqual(1, session.RestartCount);
            Assert.AreEqual(LevelFlowState.Playing, controller.State);

            session.EmitOutcome(new LevelOutcome(true, 8, 11f));
            await UniTask.WaitUntil(() => winSaveCompleted);

            Assert.AreEqual(LevelFlowState.Completed, controller.State);
            Assert.AreEqual(1, save.State.currentLevelIndex);

            using var verifier = new JsonSaveService(_tempDir, saveConfig);
            await verifier.LoadAsync(CancellationToken.None);
            Assert.AreEqual(1, verifier.State.currentLevelIndex);
        });

        [UnityTest]
        public IEnumerator FakeAdServiceAndAdsManager_InterstitialAndRewarded_InPlayMode() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            using var save = new JsonSaveService(_tempDir, saveConfig);
            await save.LoadAsync(CancellationToken.None);

            AdsConfig adsConfig = CreateSO<AdsConfig>();
            adsConfig.interstitialMinLevel = 1;
            adsConfig.firstAdDelaySeconds = 0f;
            adsConfig.cooldownBetweenInterstitialsSeconds = 0f;
            adsConfig.cooldownAfterRewardedSeconds = 0f;
            adsConfig.rewardedPlacements.Add(new RewardedPlacementConfig
            {
                placementId = "double_coins",
                dailyCap = 3
            });

            var fakeAds = new FakeAdService { SimulatedDelaySeconds = 0.01f };
            var time = new FixedTimeService(new DateTime(2025, 10, 1, 12, 0, 0, DateTimeKind.Utc));
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            var visibilityEvents = new List<bool>();
            using IDisposable visSub = bus.Subscribe<AdVisibilityChangedMessage>(m => visibilityEvents.Add(m.IsFullscreenAdOpen));

            var manager = new AdsManager(adsConfig, fakeAds, save, time, bus, analytics);

            AdResult interResult = await manager.ShowInterstitialAsync("Win", 2, CancellationToken.None);
            Assert.AreEqual(AdResult.Completed, interResult);
            Assert.AreEqual(1, manager.SessionInterstitialCount);

            AdResult rewardResult = await manager.ShowRewardedAsync("double_coins", 2, CancellationToken.None);
            Assert.AreEqual(AdResult.Completed, rewardResult);
            Assert.AreEqual(1, manager.SessionRewardedCount);

            CollectionAssert.AreEqual(new[] { true, false, true, false }, visibilityEvents);
        });

        [UnityTest]
        public IEnumerator FakeIapServiceAndPurchaseProcessor_EndToEndPurchase_InPlayMode() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig saveConfig = CreateSaveConfig();
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            using var save = new JsonSaveService(_tempDir, saveConfig, messageBus: bus);
            await save.LoadAsync(CancellationToken.None);

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "remove_ads",
                isConsumable = false,
                isRemoveAds = true,
                fallbackLocalizedPrice = "$2.99",
                grants = new List<RewardGrant>
                {
                    new RewardGrant("gem", 200, true),
                    new RewardGrant("hint", 5, false)
                }
            });

            AdsConfig adsConfig = CreateSO<AdsConfig>();
            adsConfig.removeAdsProductId = "remove_ads";
            adsConfig.interstitialMinLevel = 0;
            adsConfig.firstAdDelaySeconds = 0f;

            var economy = new EconomyService(save, currencyConfig, analytics: analytics, messageBus: bus);
            var inventory = new InventoryService(save, invConfig, analytics);
            var processor = new PurchaseProcessor(iapConfig, new NoOpReceiptValidator(), save, economy, inventory, bus, analytics);
            var iap = new FakeIapService(iapConfig, processor);
            var ads = new AdsManager(adsConfig, new FakeAdService(), save, new FixedTimeService(DateTime.UtcNow), bus, analytics);

            await iap.InitializeAsync(CancellationToken.None);
            Assert.IsTrue(iap.IsInitialized);

            PurchaseResult result = await iap.PurchaseAsync("remove_ads", CancellationToken.None);
            Assert.AreEqual(PurchaseStatus.Succeeded, result.Status);
            Assert.IsTrue(iap.HasEntitlement("remove_ads"));
            Assert.AreEqual(200, economy.GetBalance("gem"));
            Assert.AreEqual(5, inventory.GetCount("hint"));
            Assert.IsTrue(ads.HasRemoveAds());
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 5, CancellationToken.None));

            using var reloaded = new JsonSaveService(_tempDir, saveConfig);
            await reloaded.LoadAsync(CancellationToken.None);
            Assert.IsTrue(reloaded.State.entitlements["remove_ads"]);
            Assert.AreEqual(200, reloaded.State.currencies["gem"]);
            Assert.AreEqual(5, reloaded.State.inventory["hint"]);
        });

        [UnityTest]
        public IEnumerator CurrencyFlyAndScatterAnimations_CompleteAndReleasePoolCleanly() => UniTask.ToCoroutine(async () =>
        {
            GameObject canvasGo = new GameObject("FxTestCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(canvasGo);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            GameObject targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(canvasGo.transform, false);
            RectTransform targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.anchoredPosition = new Vector2(200f, 300f);

            GameObject fxGo = new GameObject("FxHost", typeof(RectTransform));
            fxGo.transform.SetParent(canvasGo.transform, false);
            CurrencyFlyAnimation fly = fxGo.AddComponent<CurrencyFlyAnimation>();
            fly.CoinCount = 4;
            fly.DefaultTarget = targetRect;

            int arrived = 0;
            bool allArrived = false;
            fly.OnCoinArrived += () => arrived++;
            fly.OnAllCoinsArrived += () => allArrived = true;

            await fly.PlayAsync(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f), targetRect, isScreenPos: true);

            Assert.AreEqual(4, arrived);
            Assert.IsTrue(allArrived);
            Assert.AreEqual(0, fly.ActiveCoinCount);

            CurrencyScatterAnimation scatter = fxGo.AddComponent<CurrencyScatterAnimation>();
            scatter.CoinCount = 4;

            int disappeared = 0;
            bool allDisappeared = false;
            scatter.OnCoinDisappeared += () => disappeared++;
            scatter.OnAllCoinsDisappeared += () => allDisappeared = true;

            await scatter.PlayAsync(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f), isScreenPos: true);

            Assert.AreEqual(4, disappeared);
            Assert.IsTrue(allDisappeared);
            Assert.AreEqual(0, scatter.ActiveCoinCount);
        });

        private SaveConfig CreateSaveConfig()
        {
            SaveConfig config = CreateSO<SaveConfig>();
            config.FileName = "playmode_save.json";
            config.CurrentSchemaVersion = 1;
            config.EnableObfuscation = true;
            config.ObfuscationKey = "PlayModeTestKey";
            config.SettingsDebounceSeconds = 0f;
            return config;
        }

        private T CreateSO<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }

        private sealed class FixedTimeService : ITimeService
        {
            public DateTime UtcNow { get; set; }
            public bool IsTimeVerified => true;
            public TimeSpan DebugOffset { get; set; }

            public FixedTimeService(DateTime utcNow)
            {
                UtcNow = utcNow;
            }

            public UniTask<bool> SyncAsync(CancellationToken ct) => UniTask.FromResult(true);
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

        private sealed class PlayModeTestSession : ILevelSession, IRevivable
        {
            public bool CanRevive { get; set; }
            public int RestartCount { get; private set; }
            public event Action<LevelOutcome> Completed;

            public UniTask LoadAsync(LevelContext context, CancellationToken ct) => UniTask.CompletedTask;
            public void StartLevel() { }
            public void Pause() { }
            public void Resume() { }

            public UniTask RestartAsync(CancellationToken ct)
            {
                RestartCount++;
                return UniTask.CompletedTask;
            }

            public UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct) => UniTask.FromResult(CanRevive);
            public ValueTask DisposeAsync() => default;

            public void EmitOutcome(LevelOutcome outcome)
            {
                Completed?.Invoke(outcome);
            }
        }
    }
}
