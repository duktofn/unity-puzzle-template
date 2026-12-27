using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class EconomyService : IEconomyService, IDisposable
    {
        private readonly ISaveService _saveService;
        private readonly CurrencyConfig _currencyConfig;
        private readonly ShopConfig _shopConfig;
        private readonly IInventoryService _inventoryService;
        private readonly IRemoteConfigService _remoteConfig;
        private readonly IAnalyticsService _analytics;
        private readonly IMessageBus _messageBus;
        private readonly Dictionary<string, ObservableProperty<long>> _observables =
            new Dictionary<string, ObservableProperty<long>>(StringComparer.Ordinal);
        private readonly ObservableProperty<long> _emptyObservable = new ObservableProperty<long>(0);

        public EconomyService(
            ISaveService saveService,
            CurrencyConfig currencyConfig,
            ShopConfig shopConfig = null,
            IInventoryService inventoryService = null,
            IRemoteConfigService remoteConfig = null,
            IAnalyticsService analytics = null,
            IMessageBus messageBus = null)
        {
            _saveService = saveService;
            _currencyConfig = currencyConfig;
            _shopConfig = shopConfig;
            _inventoryService = inventoryService;
            _remoteConfig = remoteConfig;
            _analytics = analytics;
            _messageBus = messageBus;
            EnsureDefaultBalances();
            _saveService.StateReloaded += RefreshObservables;
        }

        public void Dispose()
        {
            _saveService.StateReloaded -= RefreshObservables;
            foreach (var pair in _observables)
            {
                pair.Value.Dispose();
            }

            _observables.Clear();
            _emptyObservable.Dispose();
        }

        public long GetBalance(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId))
            {
                return 0;
            }

            EnsureDefaultBalances();
            var currencies = _saveService.State.currencies;
            return currencies.TryGetValue(currencyId, out var balance) ? balance : 0;
        }

        public bool CanAfford(Cost cost)
        {
            if (string.IsNullOrEmpty(cost.currencyId) || cost.amount < 0)
            {
                return false;
            }

            return GetBalance(cost.currencyId) >= cost.amount;
        }

        public bool TrySpend(Cost cost, string source)
        {
            if (string.IsNullOrEmpty(cost.currencyId) || cost.amount <= 0)
            {
                return false;
            }

            var current = GetBalance(cost.currencyId);
            if (current < cost.amount)
            {
                return false;
            }

            var next = current - cost.amount;
            CommitChange(cost.currencyId, -cost.amount, next, source);
            return true;
        }

        public void Grant(string currencyId, long amount, string source)
        {
            if (string.IsNullOrEmpty(currencyId) || amount <= 0)
            {
                return;
            }

            var current = GetBalance(currencyId);
            var next = current >= 0 && amount > long.MaxValue - current ? long.MaxValue : current + amount;
            var appliedDelta = next - current;
            if (appliedDelta == 0)
            {
                return;
            }

            CommitChange(currencyId, appliedDelta, next, source);
        }

        public void SetBalance(string currencyId, long amount, string source)
        {
            if (string.IsNullOrEmpty(currencyId) || amount < 0)
            {
                return;
            }

            var current = GetBalance(currencyId);
            var delta = amount - current;
            if (delta == 0)
            {
                return;
            }

            CommitChange(currencyId, delta, amount, source);
        }

        public IReadOnlyObservableProperty<long> ObserveBalance(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId))
            {
                return _emptyObservable;
            }

            if (_observables.TryGetValue(currencyId, out var observable))
            {
                return observable;
            }

            observable = new ObservableProperty<long>(GetBalance(currencyId));
            _observables[currencyId] = observable;
            return observable;
        }

        public Cost GetEffectiveCost(string priceKey, Cost defaultCost)
        {
            if (_remoteConfig == null || string.IsNullOrEmpty(priceKey))
            {
                return defaultCost;
            }

            if (_remoteConfig.TryGetOverride<Cost>(priceKey, out var costOverride) &&
                !string.IsNullOrEmpty(costOverride.currencyId) &&
                costOverride.amount >= 0)
            {
                return costOverride;
            }

            if (_remoteConfig.TryGetOverride<long>(priceKey, out var longAmount) && longAmount >= 0)
            {
                return new Cost(defaultCost.currencyId, longAmount);
            }

            if (_remoteConfig.TryGetOverride<int>(priceKey, out var intAmount) && intAmount >= 0)
            {
                return new Cost(defaultCost.currencyId, intAmount);
            }

            return defaultCost;
        }

        public bool TryBuyShopBundle(string bundleId, string source = "shop_bundle")
        {
            if (_shopConfig == null ||
                !_shopConfig.TryGetBundle(bundleId, out var bundle) ||
                !string.IsNullOrEmpty(bundle.iapProductId))
            {
                return false;
            }

            var effectiveCost = GetEffectiveCost($"shop.{bundle.id}.cost", bundle.cost);
            if (!IsHardCurrency(effectiveCost.currencyId) && GrantsHardCurrency(bundle.grants))
            {
                return false;
            }

            if (_inventoryService == null && HasItemGrants(bundle.grants))
            {
                return false;
            }

            if (effectiveCost.amount < 0)
            {
                return false;
            }

            if (effectiveCost.amount > 0 && !CanAfford(effectiveCost))
            {
                return false;
            }

            using (_saveService.BeginSaveBatch())
            {
                if (effectiveCost.amount > 0 && !TrySpend(effectiveCost, source))
                {
                    return false;
                }

                if (bundle.grants != null)
                {
                    for (var i = 0; i < bundle.grants.Count; i++)
                    {
                        var grant = bundle.grants[i];
                        if (grant.amount <= 0 || string.IsNullOrEmpty(grant.targetId))
                        {
                            continue;
                        }

                        if (grant.isCurrency)
                        {
                            Grant(grant.targetId, grant.amount, source);
                        }
                        else
                        {
                            _inventoryService.Add(grant.targetId, grant.amount, source);
                        }
                    }
                }
            }

            return true;
        }

        private void RefreshObservables()
        {
            EnsureDefaultBalances();
            if (_observables.Count == 0)
            {
                return;
            }

            var currencies = _saveService.State?.currencies;
            var snapshot = new List<KeyValuePair<string, ObservableProperty<long>>>(_observables);
            for (var i = 0; i < snapshot.Count; i++)
            {
                var pair = snapshot[i];
                var balance = currencies != null && currencies.TryGetValue(pair.Key, out var value) ? value : 0L;
                pair.Value.Value = balance;
            }
        }

        private void EnsureDefaultBalances()
        {
            if (_currencyConfig == null || _currencyConfig.Currencies == null || _saveService.State == null)
            {
                return;
            }

            var currencies = _saveService.State.currencies;
            var definitions = _currencyConfig.Currencies;
            for (var i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def != null && !string.IsNullOrEmpty(def.id) && !currencies.ContainsKey(def.id))
                {
                    currencies[def.id] = Math.Max(0L, def.initialBalance);
                }
            }
        }

        private void CommitChange(string currencyId, long delta, long newBalance, string source)
        {
            _saveService.State.currencies[currencyId] = newBalance;

            if (_observables.TryGetValue(currencyId, out var observable))
            {
                observable.Value = newBalance;
            }

            _messageBus?.Publish(new CurrencyChangedMessage(currencyId, delta, newBalance, source));

            if (_analytics != null)
            {
                var eventName = delta >= 0 ? "currency_earned" : "currency_spent";
                var absDelta = delta == long.MinValue ? long.MaxValue : Math.Abs(delta);
                _analytics.Track(eventName, new Dictionary<string, object>
                {
                    { "currency_id", currencyId },
                    { "amount", absDelta },
                    { "balance", newBalance },
                    { "source", source ?? string.Empty }
                });
            }

            _saveService.SaveAsync(SaveReason.Transaction, CancellationToken.None).Forget();
        }

        private bool IsHardCurrency(string currencyId)
        {
            return _currencyConfig != null &&
                   _currencyConfig.TryGetDefinition(currencyId, out var def) &&
                   def.isHardCurrency;
        }

        private bool GrantsHardCurrency(List<RewardGrant> grants)
        {
            if (grants == null)
            {
                return false;
            }

            for (var i = 0; i < grants.Count; i++)
            {
                var grant = grants[i];
                if (grant.isCurrency && grant.amount > 0 && IsHardCurrency(grant.targetId))
                {
                    return true;
                }
            }

            return false;
        }
        private static bool HasItemGrants(List<RewardGrant> grants)
        {
            if (grants == null)
            {
                return false;
            }

            for (var i = 0; i < grants.Count; i++)
            {
                var grant = grants[i];
                if (!grant.isCurrency && grant.amount > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
