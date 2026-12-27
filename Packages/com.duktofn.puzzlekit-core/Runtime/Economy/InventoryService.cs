using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class InventoryService : IInventoryService, IDisposable
    {
        private readonly ISaveService _saveService;
        private readonly InventoryConfig _config;
        private readonly IAnalyticsService _analytics;
        private readonly Dictionary<string, ObservableProperty<int>> _observables =
            new Dictionary<string, ObservableProperty<int>>(StringComparer.Ordinal);
        private readonly ObservableProperty<int> _emptyObservable = new ObservableProperty<int>(0);

        public InventoryService(
            ISaveService saveService,
            InventoryConfig config,
            IAnalyticsService analytics = null)
        {
            _saveService = saveService;
            _config = config;
            _analytics = analytics;
            EnsureDefaultCounts();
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

        public int GetCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return 0;
            }

            EnsureDefaultCounts();
            var inventory = _saveService.State.inventory;
            return inventory.TryGetValue(itemId, out var count) ? count : 0;
        }

        public void Add(string itemId, int amount, string source)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return;
            }

            var current = GetCount(itemId);
            var next = current >= 0 && amount > int.MaxValue - current ? int.MaxValue : current + amount;
            var appliedDelta = next - current;
            if (appliedDelta == 0)
            {
                return;
            }

            CommitChange(itemId, appliedDelta, next, source);
        }

        public bool TryConsume(string itemId, int amount, string source)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0)
            {
                return false;
            }

            var current = GetCount(itemId);
            if (current < amount)
            {
                return false;
            }

            CommitChange(itemId, -amount, current - amount, source);
            return true;
        }

        public void SetCount(string itemId, int count, string source)
        {
            if (string.IsNullOrEmpty(itemId) || count < 0)
            {
                return;
            }

            var current = GetCount(itemId);
            var delta = count - current;
            if (delta == 0)
            {
                return;
            }

            CommitChange(itemId, delta, count, source);
        }

        public IReadOnlyObservableProperty<int> ObserveCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return _emptyObservable;
            }

            if (_observables.TryGetValue(itemId, out var observable))
            {
                return observable;
            }

            observable = new ObservableProperty<int>(GetCount(itemId));
            _observables[itemId] = observable;
            return observable;
        }

        private void RefreshObservables()
        {
            EnsureDefaultCounts();
            if (_observables.Count == 0)
            {
                return;
            }

            var inventory = _saveService.State?.inventory;
            var snapshot = new List<KeyValuePair<string, ObservableProperty<int>>>(_observables);
            for (var i = 0; i < snapshot.Count; i++)
            {
                var pair = snapshot[i];
                var count = inventory != null && inventory.TryGetValue(pair.Key, out var value) ? value : 0;
                pair.Value.Value = count;
            }
        }

        private void EnsureDefaultCounts()
        {
            if (_config == null || _config.Items == null || _saveService.State == null)
            {
                return;
            }

            var inventory = _saveService.State.inventory;
            var definitions = _config.Items;
            for (var i = 0; i < definitions.Count; i++)
            {
                var def = definitions[i];
                if (def != null && !string.IsNullOrEmpty(def.id) && !inventory.ContainsKey(def.id))
                {
                    inventory[def.id] = Math.Max(0, def.initialCount);
                }
            }
        }

        private void CommitChange(string itemId, int delta, int newCount, string source)
        {
            _saveService.State.inventory[itemId] = newCount;

            if (_observables.TryGetValue(itemId, out var observable))
            {
                observable.Value = newCount;
            }

            if (_analytics != null)
            {
                var eventName = delta >= 0 ? "item_earned" : "item_consumed";
                var absDelta = delta == int.MinValue ? int.MaxValue : Math.Abs(delta);
                _analytics.Track(eventName, new Dictionary<string, object>
                {
                    { "item_id", itemId },
                    { "amount", absDelta },
                    { "count", newCount },
                    { "source", source ?? string.Empty }
                });
            }

            _saveService.SaveAsync(SaveReason.Transaction, CancellationToken.None).Forget();
        }
    }
}
