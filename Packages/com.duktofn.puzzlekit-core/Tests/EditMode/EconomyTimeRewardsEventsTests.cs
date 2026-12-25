using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class EconomyTimeRewardsEventsTests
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
        public void EconomyService_GrantSpendShopBundlesAndRemotePriceOverride()
        {
            var save = new MemorySaveService();
            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            ShopConfig shopConfig = CreateSO<ShopConfig>();
            SetPrivateField(shopConfig, "_bundles", new List<ShopBundleDefinition>
            {
                new ShopBundleDefinition
                {
                    id = "gem_to_coin",
                    cost = new Cost("gem", 10),
                    grants = new List<RewardGrant> { new RewardGrant("coin", 500, true) }
                },
                new ShopBundleDefinition
                {
                    id = "coin_to_gem",
                    cost = new Cost("coin", 100),
                    grants = new List<RewardGrant> { new RewardGrant("gem", 5, true) }
                }
            });

            var remoteConfig = new StubRemoteConfigService();
            remoteConfig.SetOverride("shop.gem_to_coin.cost", 20L);

            var economy = new EconomyService(save, currencyConfig, shopConfig, remoteConfig: remoteConfig);

            long observedCoin = -1;
            using IDisposable sub = economy.ObserveBalance("coin").Subscribe(v => observedCoin = v);
            Assert.AreEqual(0, observedCoin);

            economy.Grant("gem", 25, "test");
            Assert.AreEqual(25, economy.GetBalance("gem"));
            Assert.AreEqual(20, economy.GetEffectiveCost("shop.gem_to_coin.cost", new Cost("gem", 10)).amount);

            Assert.IsTrue(economy.TryBuyShopBundle("gem_to_coin"));
            Assert.AreEqual(5, economy.GetBalance("gem"));
            Assert.AreEqual(500, economy.GetBalance("coin"));
            Assert.AreEqual(500, observedCoin);

            Assert.IsFalse(economy.TryBuyShopBundle("coin_to_gem"));
            Assert.AreEqual(500, economy.GetBalance("coin"));
            Assert.AreEqual(5, economy.GetBalance("gem"));

            Assert.IsTrue(economy.TrySpend(new Cost("coin", 200), "upgrade"));
            Assert.AreEqual(300, economy.GetBalance("coin"));
            Assert.IsFalse(economy.TrySpend(new Cost("coin", 400), "too_expensive"));
        }

        [Test]
        public void InventoryService_AddConsumeAndObserveCount()
        {
            var save = new MemorySaveService();
            InventoryConfig config = CreateSO<InventoryConfig>();
            SetPrivateField(config, "_items", new List<ItemDefinition>
            {
                new ItemDefinition { id = "shuffle", initialCount = 1 }
            });

            var inventory = new InventoryService(save, config);
            int observed = -1;
            using IDisposable sub = inventory.ObserveCount("shuffle").Subscribe(v => observed = v);

            Assert.AreEqual(1, observed);
            inventory.Add("shuffle", 3, "reward");
            Assert.AreEqual(4, inventory.GetCount("shuffle"));
            Assert.AreEqual(4, observed);

            Assert.IsTrue(inventory.TryConsume("shuffle", 2, "gameplay"));
            Assert.AreEqual(2, inventory.GetCount("shuffle"));
            Assert.IsFalse(inventory.TryConsume("shuffle", 5, "gameplay"));
        }

        [UnityTest]
        public IEnumerator AuthoritativeTimeService_ImmuneToWallClockTamperAndOfflineUnverified() => UniTask.ToCoroutine(async () =>
        {
            TimeConfig config = CreateSO<TimeConfig>();
            var clock = new FakeMonotonicClock(100d);

            var offlineService = new AuthoritativeTimeService(config, new StubTimeProbe(null), clock);
            Assert.IsFalse(await offlineService.SyncAsync(CancellationToken.None));
            Assert.IsFalse(offlineService.IsTimeVerified);

            var anchoredUtc = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            var onlineService = new AuthoritativeTimeService(config, new StubTimeProbe(anchoredUtc), clock);
            Assert.IsTrue(await onlineService.SyncAsync(CancellationToken.None));
            Assert.IsTrue(onlineService.IsTimeVerified);
            Assert.AreEqual(anchoredUtc, onlineService.UtcNow);

            clock.RealtimeSinceStartupSeconds = 160d;
            Assert.AreEqual(anchoredUtc.AddSeconds(60), onlineService.UtcNow);

            clock.RealtimeSinceStartupSeconds = 50d;
            Assert.AreEqual(anchoredUtc.AddSeconds(60), onlineService.UtcNow);
        });

        [Test]
        public void RewardService_TogglesOfflineLockStreakIncrementBreakAndRecovery()
        {
            var save = new MemorySaveService();
            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            TimeConfig timeConfig = CreateSO<TimeConfig>();
            var economy = new EconomyService(save, currencyConfig);
            var inventory = new InventoryService(save, invConfig);
            var time = new FakeTimeService(new DateTime(2025, 7, 1, 10, 0, 0, DateTimeKind.Utc), verified: false);

            RewardConfig dailyOnlyConfig = CreateRewardConfig(dailyEnabled: true, weeklyEnabled: false, recoveryEnabled: true);
            var dailyOnly = new RewardService(dailyOnlyConfig, timeConfig, time, save, economy, inventory);
            Assert.IsTrue(dailyOnly.IsDailyEnabled);
            Assert.IsFalse(dailyOnly.IsWeeklyEnabled);
            Assert.IsFalse(dailyOnly.CanClaimDaily);
            Assert.AreEqual(0, dailyOnly.ClaimDaily().Count);

            RewardConfig fullConfig = CreateRewardConfig(dailyEnabled: true, weeklyEnabled: true, recoveryEnabled: true);
            var rewards = new RewardService(fullConfig, timeConfig, time, save, economy, inventory);
            Assert.IsFalse(rewards.CanClaimDaily);
            Assert.IsFalse(rewards.CanClaimWeekly);

            time.IsTimeVerified = true;
            Assert.IsTrue(rewards.CanClaimDaily);
            Assert.AreEqual(1, rewards.ClaimDaily().Count);
            Assert.IsFalse(rewards.CanClaimDaily);
            Assert.AreEqual(100, economy.GetBalance("coin"));

            Assert.IsTrue(rewards.CanClaimWeekly);
            rewards.ClaimWeekly();
            Assert.AreEqual(1, rewards.WeeklyStreakDay);

            time.UtcNow = time.UtcNow.AddDays(1);
            rewards.ClaimWeekly();
            Assert.AreEqual(2, rewards.WeeklyStreakDay);

            time.UtcNow = time.UtcNow.AddDays(2);
            Assert.AreEqual(0, rewards.WeeklyStreakDay);
            Assert.IsTrue(rewards.CanRecoverWeeklyStreak);

            Assert.IsTrue(rewards.TryRecoverWeeklyStreak("rewarded_ad"));
            Assert.AreEqual(2, rewards.WeeklyStreakDay);
            Assert.IsFalse(rewards.CanRecoverWeeklyStreak);

            rewards.ClaimWeekly();
            Assert.AreEqual(3, rewards.WeeklyStreakDay);
        }

        [Test]
        public void EventDealService_FixedUtcWindowAndPersonalCountdown()
        {
            var save = new MemorySaveService();
            var time = new FakeTimeService(new DateTime(2025, 8, 10, 12, 0, 0, DateTimeKind.Utc), verified: true);

            EventDealConfig config = CreateSO<EventDealConfig>();
            SetPrivateField(config, "_deals", new List<EventDealDefinition>
            {
                new EventDealDefinition
                {
                    id = "weekend_sale",
                    titleKey = "sale_title",
                    enabled = true,
                    isPersonalCountdown = false,
                    startUtcIso = "2025-08-10T00:00:00Z",
                    endUtcIso = "2025-08-11T00:00:00Z"
                },
                new EventDealDefinition
                {
                    id = "starter_pack",
                    titleKey = "starter_title",
                    enabled = true,
                    isPersonalCountdown = true,
                    personalDurationHours = 2f
                }
            });

            var service = new EventDealService(config, time, save);

            IReadOnlyList<ActiveEventDeal> initialDeals = service.GetActiveDeals();
            Assert.AreEqual(1, initialDeals.Count);
            Assert.AreEqual("weekend_sale", initialDeals[0].Id);

            Assert.IsTrue(service.TryUnlockPersonalDeal("starter_pack"));
            Assert.IsFalse(service.TryUnlockPersonalDeal("starter_pack"));

            IReadOnlyList<ActiveEventDeal> bothDeals = service.GetActiveDeals();
            Assert.AreEqual(2, bothDeals.Count);

            service.MarkDealClaimed("starter_pack");
            IReadOnlyList<ActiveEventDeal> afterClaim = service.GetActiveDeals();
            Assert.IsTrue(afterClaim[1].IsClaimed);

            time.UtcNow = time.UtcNow.AddHours(3);
            IReadOnlyList<ActiveEventDeal> afterPersonalExpiry = service.GetActiveDeals();
            Assert.AreEqual(1, afterPersonalExpiry.Count);
            Assert.AreEqual("weekend_sale", afterPersonalExpiry[0].Id);

            time.UtcNow = new DateTime(2025, 8, 11, 0, 0, 1, DateTimeKind.Utc);
            Assert.AreEqual(0, service.GetActiveDeals().Count);
        }

        private RewardConfig CreateRewardConfig(bool dailyEnabled, bool weeklyEnabled, bool recoveryEnabled)
        {
            RewardConfig config = CreateSO<RewardConfig>();
            SetPrivateField(config, "_dailyEnabled", dailyEnabled);
            SetPrivateField(config, "_dailyRewards", new List<RewardGrant> { new RewardGrant("coin", 100, true) });
            SetPrivateField(config, "_weeklyEnabled", weeklyEnabled);
            SetPrivateField(config, "_streakRecoveryEnabled", recoveryEnabled);
            SetPrivateField(config, "_streakRecoveryCost", new Cost("gem", 50));

            var days = new List<WeeklyDayReward>();
            for (int day = 1; day <= 7; day++)
            {
                days.Add(new WeeklyDayReward
                {
                    dayNumber = day,
                    grants = new List<RewardGrant> { new RewardGrant("coin", day * 50, true) }
                });
            }

            SetPrivateField(config, "_weeklyDays", days);
            return config;
        }

        private T CreateSO<T>() where T : ScriptableObject
        {
            T instance = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(instance);
            return instance;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private sealed class FakeMonotonicClock : IMonotonicClock
        {
            public double RealtimeSinceStartupSeconds { get; set; }

            public FakeMonotonicClock(double initialSeconds)
            {
                RealtimeSinceStartupSeconds = initialSeconds;
            }
        }

        private sealed class StubTimeProbe : ITimeHttpProbe
        {
            private readonly DateTime? _utc;

            public StubTimeProbe(DateTime? utc)
            {
                _utc = utc;
            }

            public UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct)
            {
                return UniTask.FromResult(_utc);
            }
        }

        private sealed class FakeTimeService : ITimeService
        {
            public DateTime UtcNow { get; set; }
            public bool IsTimeVerified { get; set; }
            public TimeSpan DebugOffset { get; set; }

            public FakeTimeService(DateTime utcNow, bool verified)
            {
                UtcNow = utcNow;
                IsTimeVerified = verified;
            }

            public UniTask<bool> SyncAsync(CancellationToken ct) => UniTask.FromResult(IsTimeVerified);
        }

        private sealed class StubRemoteConfigService : IRemoteConfigService
        {
            private readonly Dictionary<string, object> _overrides = new Dictionary<string, object>();

            public bool IsFetched => true;

            public void SetOverride(string key, object value) => _overrides[key] = value;
            public UniTask<bool> FetchAsync(CancellationToken ct) => UniTask.FromResult(true);

            public bool TryGetOverride<T>(string key, out T value)
            {
                if (_overrides.TryGetValue(key, out object raw) && raw is T typed)
                {
                    value = typed;
                    return true;
                }

                value = default;
                return false;
            }
        }

        private sealed class MemorySaveService : ISaveService
        {
            public bool IsLoaded => true;
            public PlayerSaveState State { get; } = new PlayerSaveState();

            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;
            public UniTask SaveAsync(SaveReason reason, CancellationToken ct) => UniTask.CompletedTask;
            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }
            public void WipeAll() { }
        }
    }
}
