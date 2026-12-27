using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class MonetizationAndTelemetryTests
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
        public IEnumerator AdsManager_InterstitialCooldownsDailyCapAndClosedEarlyZeroReward() => UniTask.ToCoroutine(async () =>
        {
            AdsConfig config = CreateSO<AdsConfig>();
            config.interstitialMinLevel = 3;
            config.firstAdDelaySeconds = 60f;
            config.cooldownBetweenInterstitialsSeconds = 90f;
            config.cooldownAfterRewardedSeconds = 45f;
            config.rewardedPlacements.Add(new RewardedPlacementConfig
            {
                placementId = "revive",
                minLevel = 0,
                dailyCap = 2,
                cooldownSeconds = 0f
            });

            var fakeAd = new FakeAdService();
            var save = new RecordingSaveService();
            var time = new FakeTimeService(new DateTime(2025, 9, 1, 10, 0, 0, DateTimeKind.Utc));
            var clock = new FakeMonotonicClock(100d);
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            using var ads = new AdsManager(config, fakeAd, save, time, bus, analytics, monotonicClock: clock);

            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 2, CancellationToken.None));
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 3, CancellationToken.None));

            time.UtcNow = time.UtcNow.AddSeconds(61);
            clock.RealtimeSinceStartupSeconds += 61d;
            Assert.AreEqual(AdResult.Completed, await ads.ShowInterstitialAsync("Win", 3, CancellationToken.None));
            Assert.AreEqual(1, ads.SessionInterstitialCount);

            time.UtcNow = time.UtcNow.AddSeconds(30);
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 4, CancellationToken.None));

            time.UtcNow = time.UtcNow.AddSeconds(65);
            fakeAd.SimulatedRewardedResult = AdResult.ClosedEarly;
            Assert.AreEqual(AdResult.ClosedEarly, await ads.ShowRewardedAsync("revive", 4, CancellationToken.None));
            Assert.AreEqual(0, ads.SessionRewardedCount);
            Assert.IsFalse(save.State.adState.rewardedClaimsToday.ContainsKey("revive"));

            fakeAd.SimulatedRewardedResult = AdResult.Completed;
            Assert.AreEqual(AdResult.Completed, await ads.ShowRewardedAsync("revive", 4, CancellationToken.None));
            Assert.AreEqual(1, ads.SessionRewardedCount);

            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 5, CancellationToken.None));

            time.UtcNow = time.UtcNow.AddSeconds(46);
            Assert.AreEqual(AdResult.Completed, await ads.ShowInterstitialAsync("Win", 5, CancellationToken.None));

            Assert.AreEqual(AdResult.Completed, await ads.ShowRewardedAsync("revive", 5, CancellationToken.None));
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowRewardedAsync("revive", 5, CancellationToken.None));
        });

        [UnityTest]
        public IEnumerator AdsManager_RemoveAdsModes_DisableForcedOnlyVsAdFreeWithCaps() => UniTask.ToCoroutine(async () =>
        {
            AdsConfig config = CreateSO<AdsConfig>();
            config.removeAdsProductId = "remove_ads";
            config.removeAdsMode = RemoveAdsMode.DisableForcedAdsOnly;
            config.bannerEnabled = true;
            config.interstitialMinLevel = 0;
            config.firstAdDelaySeconds = 0f;
            config.rewardedPlacements.Add(new RewardedPlacementConfig
            {
                placementId = "bonus",
                dailyCap = 1
            });

            var fakeAd = new FakeAdService { RewardedReady = false };
            var save = new RecordingSaveService();
            save.State.entitlements["remove_ads"] = true;
            var time = new FakeTimeService(new DateTime(2025, 9, 1, 10, 0, 0, DateTimeKind.Utc));
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            var ads = new AdsManager(config, fakeAd, save, time, bus, analytics);
            ads.RefreshBanner();
            Assert.IsFalse(fakeAd.BannerVisible);
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowInterstitialAsync("Win", 10, CancellationToken.None));
            Assert.AreEqual(AdResult.NotReady, await ads.ShowRewardedAsync("bonus", 10, CancellationToken.None));

            config.removeAdsMode = RemoveAdsMode.AdFreeWithRewardCaps;
            Assert.AreEqual(AdResult.Completed, await ads.ShowRewardedAsync("bonus", 10, CancellationToken.None));
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowRewardedAsync("bonus", 10, CancellationToken.None));
        });

        [UnityTest]
        public IEnumerator PurchaseProcessor_GrantSaveConfirmOrderIdempotencyAndEntitlementSync() => UniTask.ToCoroutine(async () =>
        {
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "remove_ads_bundle",
                isConsumable = false,
                isRemoveAds = true,
                grants = new List<RewardGrant> { new RewardGrant("gem", 100, true) }
            });

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            var save = new RecordingSaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            var processor = new PurchaseProcessor(iapConfig, new NoOpReceiptValidator(), save, economy, inventory, bus, analytics);

            var order = new List<string>();
            save.OnSave += () => order.Add("save");

            EntitlementChangedMessage lastEntitlement = default;
            using IDisposable entSub = bus.Subscribe<EntitlementChangedMessage>(m => lastEntitlement = m);

            PurchaseStatus status = await processor.ProcessPurchaseAsync(
                "remove_ads_bundle",
                "tx_001",
                "receipt_data",
                () =>
                {
                    Assert.AreEqual(100, economy.GetBalance("gem"));
                    order.Add("confirm");
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.Succeeded, status);
            Assert.IsTrue(processor.HasEntitlement("remove_ads_bundle"));
            Assert.AreEqual("remove_ads_bundle", lastEntitlement.ProductId);
            Assert.IsTrue(lastEntitlement.IsOwned);
            Assert.AreEqual("confirm", order[order.Count - 1]);
            Assert.AreEqual("save", order[order.Count - 2]);

            int duplicateConfirmCalls = 0;
            PurchaseStatus duplicateStatus = await processor.ProcessPurchaseAsync(
                "remove_ads_bundle",
                "tx_001",
                "receipt_data",
                () =>
                {
                    duplicateConfirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.AlreadyOwned, duplicateStatus);
            Assert.AreEqual(1, duplicateConfirmCalls);
            Assert.AreEqual(100, economy.GetBalance("gem"));
        });

        [Test]
        public void SessionTracker_ShortPauseKeepsSessionAndLongPauseSplitsSession()
        {
            var analytics = new AnalyticsService();
            var save = new RecordingSaveService();
            var now = new DateTime(2025, 9, 1, 10, 0, 0, DateTimeKind.Utc);

            var tracker = new SessionTracker(analytics, save, backgroundTimeoutSeconds: 30f, utcNowProvider: () => now);
            tracker.StartSession();
            Assert.AreEqual(1, tracker.SessionCount);
            Assert.AreEqual(1, CountEvents(analytics, "session_start"));

            tracker.OnApplicationPause(true);
            now = now.AddSeconds(20);
            tracker.OnApplicationPause(false);
            Assert.AreEqual(1, tracker.SessionCount);
            Assert.AreEqual(0, CountEvents(analytics, "session_end"));

            tracker.OnApplicationPause(true);
            now = now.AddSeconds(30);
            tracker.OnApplicationPause(false);
            Assert.AreEqual(2, tracker.SessionCount);
            Assert.AreEqual(1, CountEvents(analytics, "session_end"));
            Assert.AreEqual(2, CountEvents(analytics, "session_start"));
        }

        [Test]
        public void AnalyticsService_MultiCollectorFanOutAndRingBufferCapacity()
        {
            var analytics = new AnalyticsService(recentCapacity: 3);
            var collectorA = new RecordingCollector();
            var collectorB = new RecordingCollector();

            analytics.RegisterCollector(collectorA);
            analytics.RegisterCollector(collectorB);

            for (int i = 1; i <= 5; i++)
            {
                analytics.Track("evt_" + i);
            }

            Assert.AreEqual(5, collectorA.Events.Count);
            Assert.AreEqual(5, collectorB.Events.Count);
            Assert.AreEqual(3, analytics.RecentEvents.Count);
            Assert.AreEqual("evt_3", analytics.RecentEvents[0].EventName);
            Assert.AreEqual("evt_5", analytics.RecentEvents[2].EventName);
        }

        [UnityTest]
        public IEnumerator RemoteConfigService_MergesTypedOverridesAndFallsBackToCacheOffline() => UniTask.ToCoroutine(async () =>
        {
            string cachePath = Path.Combine(_tempDir, "remote_config_cache.json");
            const string payload =
                "{" +
                "\"schemaVersion\":1," +
                "\"configVersion\":\"2025.09\"," +
                "\"priceOverrides\":{\"shop.pack.cost\":\"150\"}," +
                "\"adsOverrides\":{\"interstitial_min_level\":\"5\",\"first_ad_delay_seconds\":\"45.5\",\"banner_enabled\":\"true\"}," +
                "\"eventOverrides\":{\"event.weekend.enabled\":\"false\"}" +
                "}";

            var online = new RemoteConfigService(
                "https://cdn.example.com/rc.json",
                cachePath,
                (_, __) => UniTask.FromResult(payload));

            Assert.IsTrue(await online.FetchAsync(CancellationToken.None));
            Assert.IsTrue(online.IsFetched);
            Assert.IsTrue(online.TryGetOverride("shop.pack.cost", out long price));
            Assert.AreEqual(150L, price);
            Assert.IsTrue(online.TryGetOverride("interstitial_min_level", out int minLevel));
            Assert.AreEqual(5, minLevel);
            Assert.IsTrue(online.TryGetOverride("first_ad_delay_seconds", out float delay));
            Assert.AreEqual(45.5f, delay, 0.001f);
            Assert.IsTrue(online.TryGetOverride("banner_enabled", out bool banner));
            Assert.IsTrue(banner);
            Assert.IsTrue(online.TryGetOverride("event.weekend.enabled", out bool eventEnabled));
            Assert.IsFalse(eventEnabled);

            var offline = new RemoteConfigService(
                "https://cdn.example.com/rc.json",
                cachePath,
                (_, __) => throw new IOException("Offline"));

            Assert.IsFalse(await offline.FetchAsync(CancellationToken.None));
            Assert.IsFalse(offline.IsFetched);
            Assert.IsTrue(offline.TryGetOverride("interstitial_min_level", out int cachedMinLevel));
            Assert.AreEqual(5, cachedMinLevel);
        });

        [UnityTest]
        public IEnumerator PurchaseProcessor_ConcurrentSameTransactionId_DeduplicatesAndGrantsOnce() => UniTask.ToCoroutine(async () =>
        {
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "gem_pack",
                isConsumable = true,
                grants = new List<RewardGrant> { new RewardGrant("gem", 50, true) }
            });

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            var save = new RecordingSaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            var validatorGate = new UniTaskCompletionSource<bool>();
            var validator = new DelegatingReceiptValidator((_, __, ___, ____) => validatorGate.Task);
            var processor = new PurchaseProcessor(iapConfig, validator, save, economy, inventory, bus, analytics);

            int confirmCalls = 0;
            UniTask<PurchaseStatus> first = processor.ProcessPurchaseAsync(
                "gem_pack",
                "tx_concurrent",
                "receipt",
                () =>
                {
                    confirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            PurchaseStatus secondStatus = await processor.ProcessPurchaseAsync(
                "gem_pack",
                "tx_concurrent",
                "receipt",
                () =>
                {
                    confirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.Failed, secondStatus);

            validatorGate.TrySetResult(true);
            PurchaseStatus firstStatus = await first;

            Assert.AreEqual(PurchaseStatus.Succeeded, firstStatus);
            Assert.AreEqual(50, economy.GetBalance("gem"));
            Assert.AreEqual(1, confirmCalls);
        });

        [UnityTest]
        public IEnumerator PurchaseProcessor_SaveFailure_RollsBackGrantsAndEntitlementForCleanRetry() => UniTask.ToCoroutine(async () =>
        {
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "starter_bundle",
                isConsumable = false,
                isRemoveAds = true,
                grants = new List<RewardGrant>
                {
                    new RewardGrant("gem", 25, true),
                    new RewardGrant("bomb", 3, false)
                }
            });

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            var save = new RecordingSaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            economy.Grant("gem", 10, "seed");
            inventory.Add("bomb", 2, "seed");
            save.NextSaveSucceeds = false;

            var processor = new PurchaseProcessor(iapConfig, new NoOpReceiptValidator(), save, economy, inventory, bus, analytics);

            int confirmCalls = 0;
            PurchaseStatus failedStatus = await processor.ProcessPurchaseAsync(
                "starter_bundle",
                "tx_save_fail",
                "receipt",
                () =>
                {
                    confirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.Failed, failedStatus);
            Assert.AreEqual(0, confirmCalls);
            Assert.AreEqual(10, economy.GetBalance("gem"));
            Assert.AreEqual(2, inventory.GetCount("bomb"));
            Assert.IsFalse(processor.HasEntitlement("starter_bundle"));
            Assert.IsFalse(save.State.entitlements.ContainsKey("starter_bundle"));
            Assert.IsFalse(save.State.processedTransactionIds.Contains("tx_save_fail"));

            save.NextSaveSucceeds = true;
            PurchaseStatus retryStatus = await processor.ProcessPurchaseAsync(
                "starter_bundle",
                "tx_save_fail",
                "receipt",
                () =>
                {
                    confirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.Succeeded, retryStatus);
            Assert.AreEqual(1, confirmCalls);
            Assert.AreEqual(35, economy.GetBalance("gem"));
            Assert.AreEqual(5, inventory.GetCount("bomb"));
            Assert.IsTrue(processor.HasEntitlement("starter_bundle"));
            Assert.IsTrue(save.State.processedTransactionIds.Contains("tx_save_fail"));
        });

        [UnityTest]
        public IEnumerator PurchaseProcessor_ValidationFailed_DoesNotGrantOrConfirm() => UniTask.ToCoroutine(async () =>
        {
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "remove_ads",
                isConsumable = false,
                isRemoveAds = true,
                grants = new List<RewardGrant> { new RewardGrant("gem", 100, true) }
            });

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            var save = new RecordingSaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            var validator = new DelegatingReceiptValidator((_, __, ___, ____) => UniTask.FromResult(false));
            var processor = new PurchaseProcessor(iapConfig, validator, save, economy, inventory, bus, analytics);

            int confirmCalls = 0;
            PurchaseStatus status = await processor.ProcessPurchaseAsync(
                "remove_ads",
                "tx_invalid",
                "bad_receipt",
                () =>
                {
                    confirmCalls++;
                    return UniTask.CompletedTask;
                },
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.ValidationFailed, status);
            Assert.AreEqual(0, economy.GetBalance("gem"));
            Assert.IsFalse(processor.HasEntitlement("remove_ads"));
            Assert.AreEqual(0, confirmCalls);
        });

        [UnityTest]
        public IEnumerator PurchaseProcessor_ConfirmCallbackThrowsAfterSave_StillTracksAnalyticsAndReturnsSucceeded() => UniTask.ToCoroutine(async () =>
        {
            IapConfig iapConfig = CreateSO<IapConfig>();
            iapConfig.products.Add(new IapProductDefinition
            {
                productId = "remove_ads_bundle",
                isConsumable = false,
                isRemoveAds = true,
                grants = new List<RewardGrant> { new RewardGrant("gem", 100, true) }
            });

            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            var save = new RecordingSaveService();
            var analytics = new AnalyticsService();
            using var bus = new MessageBus();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            var processor = new PurchaseProcessor(iapConfig, new NoOpReceiptValidator(), save, economy, inventory, bus, analytics);

            PurchaseStatus status = await processor.ProcessPurchaseAsync(
                "remove_ads_bundle",
                "tx_confirm_throws",
                "receipt_data",
                () => throw new InvalidOperationException("Store bridge disconnected"),
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.Succeeded, status);
            Assert.AreEqual(100, economy.GetBalance("gem"));
            Assert.IsTrue(processor.HasEntitlement("remove_ads_bundle"));
            Assert.AreEqual(1, CountEvents(analytics, "iap_purchase"));

            PurchaseStatus retryStatus = await processor.ProcessPurchaseAsync(
                "remove_ads_bundle",
                "tx_confirm_throws",
                "receipt_data",
                () => throw new InvalidOperationException("Store bridge disconnected"),
                CancellationToken.None);

            Assert.AreEqual(PurchaseStatus.AlreadyOwned, retryStatus);
            Assert.AreEqual(100, economy.GetBalance("gem"));
            Assert.AreEqual(1, CountEvents(analytics, "iap_purchase"));
        });

        [UnityTest]
        public IEnumerator AdsManager_ConcurrentShowGuardNullPlacementEntitlementBannerAndAdStateSave() => UniTask.ToCoroutine(async () =>
        {
            AdsConfig config = CreateSO<AdsConfig>();
            config.removeAdsProductId = "remove_ads";
            config.bannerEnabled = true;
            config.interstitialMinLevel = 0;
            config.firstAdDelaySeconds = 0f;
            config.cooldownBetweenInterstitialsSeconds = 0f;
            config.cooldownAfterRewardedSeconds = 0f;

            var adGate = new UniTaskCompletionSource<AdResult>();
            var gatedAdService = new GatedAdService(adGate);
            var save = new RecordingSaveService();
            var time = new FakeTimeService(new DateTime(2025, 9, 1, 10, 0, 0, DateTimeKind.Utc));
            var clock = new FakeMonotonicClock(10d);
            using var bus = new MessageBus();
            var analytics = new AnalyticsService();

            var visibilityEvents = new List<bool>();
            using IDisposable visSub = bus.Subscribe<AdVisibilityChangedMessage>(m => visibilityEvents.Add(m.IsFullscreenAdOpen));

            using var ads = new AdsManager(config, gatedAdService, save, time, bus, analytics, monotonicClock: clock);

            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowRewardedAsync(null, 5, CancellationToken.None));
            Assert.AreEqual(AdResult.SkippedByPolicy, await ads.ShowRewardedAsync(string.Empty, 5, CancellationToken.None));

            ads.RefreshBanner();
            Assert.IsTrue(gatedAdService.BannerVisible);

            UniTask<AdResult> firstShow = ads.ShowInterstitialAsync("Win", 5, CancellationToken.None);
            AdResult overlappingShow = await ads.ShowRewardedAsync("revive", 5, CancellationToken.None);
            Assert.AreEqual(AdResult.SkippedByPolicy, overlappingShow);

            adGate.TrySetResult(AdResult.Completed);
            Assert.AreEqual(AdResult.Completed, await firstShow);
            CollectionAssert.AreEqual(new[] { true, false }, visibilityEvents);
            Assert.Greater(save.DebouncedSaveCount, 0);

            save.State.entitlements["remove_ads"] = true;
            bus.Publish(new EntitlementChangedMessage("remove_ads", true));
            Assert.IsFalse(gatedAdService.BannerVisible);
        });

        [UnityTest]
        public IEnumerator RemoteConfigService_SupportsJsonObjectsNumbersAndCostOverrides() => UniTask.ToCoroutine(async () =>
        {
            string cachePath = Path.Combine(_tempDir, "rc_objects_cache.json");
            const string payload =
                "{" +
                "\"schemaVersion\":1," +
                "\"configVersion\":\"2026.01\"," +
                "\"priceOverrides\":{\"shop.pack.cost\":{\"currencyId\":\"gem\",\"amount\":250}}," +
                "\"adsOverrides\":{\"interstitial_min_level\":4,\"first_ad_delay_seconds\":30.5,\"banner_enabled\":true}," +
                "\"eventOverrides\":{\"event.tags\":[\"vip\",\"weekend\"]}" +
                "}";

            var service = new RemoteConfigService(
                "https://cdn.example.com/rc_objects.json",
                cachePath,
                (_, __) => UniTask.FromResult(payload));

            Assert.IsTrue(await service.FetchAsync(CancellationToken.None));
            Assert.IsTrue(service.TryGetOverride("shop.pack.cost", out Cost cost));
            Assert.AreEqual("gem", cost.currencyId);
            Assert.AreEqual(250L, cost.amount);
            Assert.IsTrue(service.TryGetOverride("interstitial_min_level", out int minLevel));
            Assert.AreEqual(4, minLevel);
            Assert.IsTrue(service.TryGetOverride("first_ad_delay_seconds", out float delay));
            Assert.AreEqual(30.5f, delay, 0.001f);
            Assert.IsTrue(service.TryGetOverride("banner_enabled", out bool banner));
            Assert.IsTrue(banner);
            Assert.IsTrue(service.TryGetOverride("event.tags", out string[] tags));
            CollectionAssert.AreEqual(new[] { "vip", "weekend" }, tags);
        });

        [UnityTest]
        public IEnumerator RemoteConfigService_HandlesNumericOverflowAndWholeNumberFloats() => UniTask.ToCoroutine(async () =>
        {
            string cachePath = Path.Combine(_tempDir, "rc_numeric_cache.json");
            const string payload =
                "{" +
                "\"schemaVersion\":1," +
                "\"configVersion\":\"2026.02\"," +
                "\"adsOverrides\":{" +
                "\"int_overflow\":3000000000," +
                "\"int_overflow_str\":\"3000000000\"," +
                "\"whole_float\":5.0," +
                "\"whole_float_str\":\"5.0\"," +
                "\"fractional_float\":5.5," +
                "\"fractional_float_str\":\"5.5\"" +
                "}" +
                "}";

            var service = new RemoteConfigService(
                "https://cdn.example.com/rc_numeric.json",
                cachePath,
                (_, __) => UniTask.FromResult(payload));

            Assert.IsTrue(await service.FetchAsync(CancellationToken.None));
            Assert.IsFalse(service.TryGetOverride("int_overflow", out int _));
            Assert.IsTrue(service.TryGetOverride("int_overflow", out long bigVal));
            Assert.AreEqual(3000000000L, bigVal);
            Assert.IsFalse(service.TryGetOverride("int_overflow_str", out int _));
            Assert.IsTrue(service.TryGetOverride("whole_float", out int wholeInt));
            Assert.AreEqual(5, wholeInt);
            Assert.IsTrue(service.TryGetOverride("whole_float", out long wholeLong));
            Assert.AreEqual(5L, wholeLong);
            Assert.IsTrue(service.TryGetOverride("whole_float_str", out int wholeStrInt));
            Assert.AreEqual(5, wholeStrInt);
            Assert.IsTrue(service.TryGetOverride("whole_float_str", out long wholeStrLong));
            Assert.AreEqual(5L, wholeStrLong);
            Assert.IsFalse(service.TryGetOverride("fractional_float", out int _));
            Assert.IsFalse(service.TryGetOverride("fractional_float_str", out int _));
        });

        private T CreateSO<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }

        private static int CountEvents(AnalyticsService analytics, string eventName)
        {
            int count = 0;
            for (int i = 0; i < analytics.RecentEvents.Count; i++)
            {
                if (analytics.RecentEvents[i].EventName == eventName)
                {
                    count++;
                }
            }

            return count;
        }

        private sealed class FakeTimeService : ITimeService
        {
            public DateTime UtcNow { get; set; }
            public bool IsTimeVerified => true;
            public TimeSpan DebugOffset { get; set; }

            public FakeTimeService(DateTime initial)
            {
                UtcNow = initial;
            }

            public UniTask<bool> SyncAsync(CancellationToken ct) => UniTask.FromResult(true);
        }

        private sealed class FakeMonotonicClock : IMonotonicClock
        {
            public double RealtimeSinceStartupSeconds { get; set; }

            public FakeMonotonicClock(double initialSeconds)
            {
                RealtimeSinceStartupSeconds = initialSeconds;
            }
        }

        private sealed class DelegatingReceiptValidator : IReceiptValidator
        {
            private readonly Func<string, string, string, CancellationToken, UniTask<bool>> _handler;

            public DelegatingReceiptValidator(Func<string, string, string, CancellationToken, UniTask<bool>> handler)
            {
                _handler = handler;
            }

            public UniTask<bool> ValidateAsync(string productId, string transactionId, string receipt, CancellationToken ct)
            {
                return _handler(productId, transactionId, receipt, ct);
            }
        }

        private sealed class GatedAdService : IAdService
        {
            private readonly UniTaskCompletionSource<AdResult> _gate;

            public bool BannerVisible { get; private set; }

            public GatedAdService(UniTaskCompletionSource<AdResult> gate)
            {
                _gate = gate;
            }

            public bool IsRewardedReady(string placementId) => true;
            public bool IsInterstitialReady() => true;
            public UniTask<AdResult> ShowRewardedAsync(string placementId, CancellationToken ct) => _gate.Task;
            public UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct) => _gate.Task;
            public void SetBannerVisible(bool visible) => BannerVisible = visible;
        }

        private sealed class RecordingSaveService : ISaveService
        {
            public bool IsLoaded => true;
            public PlayerSaveState State { get; } = new PlayerSaveState();
            public bool NextSaveSucceeds { get; set; } = true;
            public int DebouncedSaveCount { get; private set; }
            public event Action OnSave;
            public event Action StateReloaded;

            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;

            public UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct)
            {
                OnSave?.Invoke();
                return UniTask.FromResult(NextSaveSucceeds);
            }

            public bool SaveImmediate(SaveReason reason)
            {
                OnSave?.Invoke();
                return NextSaveSucceeds;
            }

            public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true)
            {
                return new BatchHandle(this, autoSaveOnDispose);
            }

            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason)
            {
                DebouncedSaveCount++;
            }

            public void WipeAll()
            {
                StateReloaded?.Invoke();
            }

            private sealed class BatchHandle : IDisposable
            {
                private readonly RecordingSaveService _owner;
                private readonly bool _autoSave;
                private bool _disposed;

                public BatchHandle(RecordingSaveService owner, bool autoSave)
                {
                    _owner = owner;
                    _autoSave = autoSave;
                }

                public void Dispose()
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;
                    if (_autoSave)
                    {
                        _owner.RequestDebouncedSave(SaveReason.Manual);
                    }
                }
            }
        }

        private sealed class RecordingCollector : IAnalyticsCollector
        {
            public List<string> Events { get; } = new List<string>();

            public void Track(string eventName, IReadOnlyDictionary<string, object> parameters)
            {
                Events.Add(eventName);
            }
        }
    }
}
