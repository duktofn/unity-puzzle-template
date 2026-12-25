using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "InventoryConfig", menuName = "PuzzleKit/Core/Inventory Config")]
    public sealed class InventoryConfig : ScriptableObject
    {
        [SerializeField] private List<ItemDefinition> _items = new List<ItemDefinition>();

        public IReadOnlyList<ItemDefinition> Items => _items;

        public bool TryGetDefinition(string itemId, out ItemDefinition definition)
        {
            if (_items != null && !string.IsNullOrEmpty(itemId))
            {
                for (var i = 0; i < _items.Count; i++)
                {
                    var entry = _items[i];
                    if (entry != null && string.Equals(entry.id, itemId, StringComparison.Ordinal))
                    {
                        definition = entry;
                        return true;
                    }
                }
            }

            definition = null;
            return false;
        }

        private void OnValidate()
        {
            if (_items == null)
            {
                return;
            }

            for (var i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null && _items[i].initialCount < 0)
                {
                    _items[i].initialCount = 0;
                }
            }
        }
    }
}
