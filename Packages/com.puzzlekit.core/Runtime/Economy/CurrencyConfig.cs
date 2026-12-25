using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "CurrencyConfig", menuName = "PuzzleKit/Core/Currency Config")]
    public sealed class CurrencyConfig : ScriptableObject
    {
        [SerializeField] private List<CurrencyDefinition> _currencies = new List<CurrencyDefinition>
        {
            new CurrencyDefinition
            {
                id = "coin",
                displayNameKey = "currency_coin",
                initialBalance = 0,
                isHardCurrency = false
            },
            new CurrencyDefinition
            {
                id = "gem",
                displayNameKey = "currency_gem",
                initialBalance = 0,
                isHardCurrency = true
            }
        };

        public IReadOnlyList<CurrencyDefinition> Currencies => _currencies;

        public bool TryGetDefinition(string currencyId, out CurrencyDefinition definition)
        {
            if (_currencies != null && !string.IsNullOrEmpty(currencyId))
            {
                for (var i = 0; i < _currencies.Count; i++)
                {
                    var entry = _currencies[i];
                    if (entry != null && string.Equals(entry.id, currencyId, StringComparison.Ordinal))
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
            if (_currencies == null)
            {
                return;
            }

            for (var i = 0; i < _currencies.Count; i++)
            {
                if (_currencies[i] != null && _currencies[i].initialBalance < 0)
                {
                    _currencies[i].initialBalance = 0;
                }
            }
        }
    }
}
