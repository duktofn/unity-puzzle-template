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

        [Test]
        public void EconomyAndInventory_WipeAllRefreshesObservablesClampsOverflowAndBatchesShopSave()
        {
            var save = new MemorySaveService();
            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            SetPrivateField(currencyConfig, "_currencies", new List<CurrencyDefinition>
            {
                new CurrencyDefinition { id = "coin", initialBalance = 50, isHardCurrency = false },
                new CurrencyDefinition { id = "gem", initialBalance = 10, isHardCurrency = true }
            });
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            SetPrivateField(invConfig, "_items", new List<ItemDefinition>
            {
                new ItemDefinition { id = "hint", initialCount = 2 }
            });
            ShopConfig shopConfig = CreateSO<ShopConfig>();
            SetPrivateField(shopConfig, "_bundles", new List<ShopBundleDefinition>
            {
                new ShopBundleDefinition
                {
                    id = "multi_grant",
                    cost = new Cost("gem", 5),
                    grants = new List<RewardGrant>
                    {
                        new RewardGrant("coin", 100, true),
                        new RewardGrant("hint", 2, false)
                    }
                },
                new ShopBundleDefinition
                {
                    id = "free_gift",
                    cost = new Cost("coin", 0),
                    grants = new List<RewardGrant>
                    {
                        new RewardGrant("coin", 25, true)
                    }
                }
            });

            using var inventory = new InventoryService(save, invConfig);
            using var economy = new EconomyService(save, currencyConfig, shopConfig, inventory);

            long observedCoin = -1;
            int observedHint = -1;
            using IDisposable coinSub = economy.ObserveBalance("coin").Subscribe(v => observedCoin = v);
            using IDisposable hintSub = inventory.ObserveCount("hint").Subscribe(v => observedHint = v);

            Assert.AreEqual(50, observedCoin);
            Assert.AreEqual(2, observedHint);
            Assert.AreEqual(0, economy.ObserveBalance(null).Value);
            Assert.AreEqual(0, inventory.ObserveCount(string.Empty).Value);

            int savesBeforeBundle = save.SaveCount;
            Assert.IsTrue(economy.TryBuyShopBundle("multi_grant"));
            Assert.AreEqual(5, economy.GetBalance("gem"));
            Assert.AreEqual(150, economy.GetBalance("coin"));
            Assert.AreEqual(4, inventory.GetCount("hint"));
            Assert.AreEqual(savesBeforeBundle + 1, save.SaveCount);

            int savesBeforeFree = save.SaveCount;
            Assert.IsTrue(economy.TryBuyShopBundle("free_gift"));
            Assert.AreEqual(175, economy.GetBalance("coin"));
            Assert.AreEqual(savesBeforeFree + 1, save.SaveCount);

            using var economyNoInventory = new EconomyService(save, currencyConfig, shopConfig, inventoryService: null);
            Assert.IsFalse(economyNoInventory.TryBuyShopBundle("multi_grant"));
            Assert.AreEqual(5, economyNoInventory.GetBalance("gem"));

            economy.SetBalance("coin", long.MaxValue - 5, "test");
            economy.Grant("coin", 100, "overflow");
            Assert.AreEqual(long.MaxValue, economy.GetBalance("coin"));

            inventory.SetCount("hint", int.MaxValue - 2, "test");
            inventory.Add("hint", 100, "overflow");
            Assert.AreEqual(int.MaxValue, inventory.GetCount("hint"));

            save.WipeAll();
            Assert.AreEqual(50, observedCoin);
            Assert.AreEqual(2, observedHint);
        }

        [Test]
        public void RewardService_Day7CompletionDoesNotOfferRecoveryAndBatchesSaves()
        {
            var save = new MemorySaveService();
            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            TimeConfig timeConfig = CreateSO<TimeConfig>();
            using var economy = new EconomyService(save, currencyConfig);
            using var inventory = new InventoryService(save, invConfig);
            var time = new FakeTimeService(new DateTime(2025, 9, 1, 10, 0, 0, DateTimeKind.Utc), verified: true);

            RewardConfig config = CreateRewardConfig(dailyEnabled: true, weeklyEnabled: true, recoveryEnabled: true);
            SetPrivateField(config, "_dailyRewards", new List<RewardGrant>
            {
                new RewardGrant("coin", 100, true),
                new RewardGrant("hint", 1, false)
            });

            var rewards = new RewardService(config, timeConfig, time, save, economy, inventory);

            int savesBeforeDaily = save.SaveCount;
            Assert.AreEqual(2, rewards.ClaimDaily().Count);
            Assert.AreEqual(savesBeforeDaily + 1, save.SaveCount);

            for (int day = 1; day <= 7; day++)
            {
                int savesBeforeWeekly = save.SaveCount;
                Assert.AreEqual(1, rewards.ClaimWeekly().Count);
                Assert.AreEqual(day, rewards.WeeklyStreakDay);
                Assert.AreEqual(savesBeforeWeekly + 1, save.SaveCount);
                time.UtcNow = time.UtcNow.AddDays(1);
            }

            time.UtcNow = time.UtcNow.AddDays(1);
            Assert.AreEqual(0, rewards.WeeklyStreakDay);
            Assert.IsFalse(rewards.CanRecoverWeeklyStreak);

            rewards.ClaimWeekly();
            time.UtcNow = time.UtcNow.AddDays(1);
            rewards.ClaimWeekly();
            time.UtcNow = time.UtcNow.AddDays(2);
            Assert.IsTrue(rewards.CanRecoverWeeklyStreak);

            economy.Grant("gem", 50, "test");
            int savesBeforeRecover = save.SaveCount;
            Assert.IsTrue(rewards.TryRecoverWeeklyStreak("gem_purchase"));
            Assert.AreEqual(savesBeforeRecover + 1, save.SaveCount);
        }

        [UnityTest]
        public IEnumerator AuthoritativeTimeService_FailedResyncClearsVerifiedAndProbeRejectsInvalidAge() => UniTask.ToCoroutine(async () =>
        {
            TimeConfig config = CreateSO<TimeConfig>();
            var clock = new FakeMonotonicClock(100d);
            var probe = new MutableTimeProbe(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc));
            var service = new AuthoritativeTimeService(config, probe, clock);

            Assert.IsTrue(await service.SyncAsync(CancellationToken.None));
            Assert.IsTrue(service.IsTimeVerified);

            probe.NextUtc = null;
            Assert.IsFalse(await service.SyncAsync(CancellationToken.None));
            Assert.IsFalse(service.IsTimeVerified);

            const string dateHeader = "Sun, 01 Jun 2025 12:00:00 GMT";
            var expectedBase = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(expectedBase.AddSeconds(45), UnityWebRequestTimeProbe.ParseServerUtc(dateHeader, "45"));
            Assert.AreEqual(expectedBase, UnityWebRequestTimeProbe.ParseServerUtc(dateHeader, "Infinity"));
            Assert.AreEqual(expectedBase, UnityWebRequestTimeProbe.ParseServerUtc(dateHeader, "1e300"));
        });

        [Test]
        public void EventDealService_BlocksPersonalDealsWhenOfflineAndPreservesClaimedState()
        {
            var save = new MemorySaveService();
            var time = new FakeTimeService(new DateTime(2025, 8, 10, 12, 0, 0, DateTimeKind.Utc), verified: false);

            EventDealConfig config = CreateSO<EventDealConfig>();
            SetPrivateField(config, "_deals", new List<EventDealDefinition>
            {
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
            Assert.IsFalse(service.TryUnlockPersonalDeal("starter_pack"));

            time.IsTimeVerified = true;
            Assert.IsTrue(service.TryUnlockPersonalDeal("starter_pack"));
            Assert.AreEqual(1, service.GetActiveDeals().Count);

            time.IsTimeVerified = false;
            Assert.AreEqual(0, service.GetActiveDeals().Count);

            save.WipeAll();
            time.IsTimeVerified = true;
            service.MarkDealClaimed("starter_pack");
            Assert.IsFalse(service.TryUnlockPersonalDeal("starter_pack"));
            Assert.IsTrue(save.State.activeDeals["starter_pack"].claimed);
        }

        [Test]
        public void EconomyAndInventory_ObserveNewKeyDuringStateReloaded_DoesNotThrow()
        {
            var save = new MemorySaveService();
            CurrencyConfig currencyConfig = CreateSO<CurrencyConfig>();
            SetPrivateField(currencyConfig, "_currencies", new List<CurrencyDefinition>
            {
                new CurrencyDefinition { id = "coin", initialBalance = 10, isHardCurrency = false },
                new CurrencyDefinition { id = "gem", initialBalance = 5, isHardCurrency = true }
            });
            InventoryConfig invConfig = CreateSO<InventoryConfig>();
            SetPrivateField(invConfig, "_items", new List<ItemDefinition>
            {
                new ItemDefinition { id = "hint", initialCount = 1 },
                new ItemDefinition { id = "undo", initialCount = 3 }
            });

            using var economy = new EconomyService(save, currencyConfig);
            using var inventory = new InventoryService(save, invConfig);

            economy.Grant("coin", 90, "setup");
            inventory.Add("hint", 4, "setup");

            long observedGem = -1;
            int observedUndo = -1;
            using IDisposable coinSub = economy.ObserveBalance("coin").Subscribe(v =>
            {
                if (v == 10)
                {
                    observedGem = economy.ObserveBalance("gem").Value;
                }
            });
            using IDisposable hintSub = inventory.ObserveCount("hint").Subscribe(v =>
            {
                if (v == 1)
                {
                    observedUndo = inventory.ObserveCount("undo").Value;
                }
            });

            Assert.DoesNotThrow(() => save.WipeAll());
            Assert.AreEqual(5, observedGem);
            Assert.AreEqual(3, observedUndo);
            Assert.AreSame(economy.ObserveBalance(string.Empty), economy.ObserveBalance(null));
            Assert.AreSame(inventory.ObserveCount(string.Empty), inventory.ObserveCount(null));
        }

        [UnityTest]
        public IEnumerator AuthoritativeTimeService_StaleFailedSyncDoesNotClearNewerVerifiedAndDateMaxOverflowRejected() => UniTask.ToCoroutine(async () =>
        {
            TimeConfig config = CreateSO<TimeConfig>();
            SetPrivateField(config, "_endpoints", new[] { "https://time.example.com" });
            var clock = new FakeMonotonicClock(200d);
            var probe = new DeferredTimeProbe();
            var service = new AuthoritativeTimeService(config, probe, clock);

            UniTask<bool> firstSync = service.SyncAsync(CancellationToken.None);
            UniTask<bool> secondSync = service.SyncAsync(CancellationToken.None);

            var anchoredUtc = new DateTime(2025, 10, 1, 8, 0, 0, DateTimeKind.Utc);
            probe.CompleteCall(1, anchoredUtc);
            Assert.IsTrue(await secondSync);
            Assert.IsTrue(service.IsTimeVerified);
            Assert.AreEqual(anchoredUtc, service.UtcNow);

            probe.CompleteCall(0, null);
            Assert.IsFalse(await firstSync);
            Assert.IsTrue(service.IsTimeVerified);
            Assert.AreEqual(anchoredUtc, service.UtcNow);

            const string maxDateHeader = "Fri, 31 Dec 9999 23:59:50 GMT";
            var expectedMaxBase = new DateTime(9999, 12, 31, 23, 59, 50, DateTimeKind.Utc);
            Assert.AreEqual(expectedMaxBase, UnityWebRequestTimeProbe.ParseServerUtc(maxDateHeader, "60"));

            const string endOfTimeHeader = "Fri, 31 Dec 9999 23:59:59 GMT";
            var expectedEndBase = new DateTime(9999, 12, 31, 23, 59, 59, DateTimeKind.Utc);
            Assert.AreEqual(expectedEndBase, UnityWebRequestTimeProbe.ParseServerUtc(endOfTimeHeader, "1"));
        });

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

        private sealed class MutableTimeProbe : ITimeHttpProbe
        {
            public DateTime? NextUtc { get; set; }

            public MutableTimeProbe(DateTime? initialUtc)
            {
                NextUtc = initialUtc;
            }

            public UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct)
            {
                return UniTask.FromResult(NextUtc);
            }
        }

        private sealed class DeferredTimeProbe : ITimeHttpProbe
        {
            private readonly List<UniTaskCompletionSource<DateTime?>> _calls = new List<UniTaskCompletionSource<DateTime?>>();

            public UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct)
            {
                var tcs = new UniTaskCompletionSource<DateTime?>();
                _calls.Add(tcs);
                return tcs.Task;
            }

            public void CompleteCall(int index, DateTime? utc)
            {
                _calls[index].TrySetResult(utc);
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
