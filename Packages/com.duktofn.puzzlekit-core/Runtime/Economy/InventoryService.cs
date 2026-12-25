using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class InventoryService : IInventoryService
    {
        private readonly ISaveService _saveService;
        private readonly InventoryConfig _config;
        private readonly IAnalyticsService _analytics;
        private readonly Dictionary<string, ObservableProperty<int>> _observables =
            new Dictionary<string, ObservableProperty<int>>(StringComparer.Ordinal);

        public InventoryService(
            ISaveService saveService,
            InventoryConfig config,
            IAnalyticsService analytics = null)
        {
            _saveService = saveService;
            _config = config;
            _analytics = analytics;
            EnsureDefaultCounts();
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

            var next = GetCount(itemId) + amount;
            CommitChange(itemId, amount, next, source);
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
            if (_observables.TryGetValue(itemId, out var observable))
            {
                return observable;
            }

            observable = new ObservableProperty<int>(GetCount(itemId));
            _observables[itemId] = observable;
            return observable;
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
                _analytics.Track(eventName, new Dictionary<string, object>
                {
                    { "item_id", itemId },
                    { "amount", Math.Abs(delta) },
                    { "count", newCount },
                    { "source", source ?? string.Empty }
                });
            }

            _saveService.SaveAsync(SaveReason.Transaction, CancellationToken.None).Forget();
        }
    }
}
