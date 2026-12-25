using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "EventDealConfig", menuName = "PuzzleKit/Core/Event Deal Config")]
    public sealed class EventDealConfig : ScriptableObject
    {
        [SerializeField] private List<EventDealDefinition> _deals = new List<EventDealDefinition>();

        public IReadOnlyList<EventDealDefinition> Deals => _deals;

        public bool TryGetDeal(string dealId, out EventDealDefinition deal)
        {
            if (_deals != null && !string.IsNullOrEmpty(dealId))
            {
                for (var i = 0; i < _deals.Count; i++)
                {
                    var entry = _deals[i];
                    if (entry != null && string.Equals(entry.id, dealId, StringComparison.Ordinal))
                    {
                        deal = entry;
                        return true;
                    }
                }
            }

            deal = null;
            return false;
        }

        private void OnValidate()
        {
            if (_deals == null)
            {
                return;
            }

            for (var i = 0; i < _deals.Count; i++)
            {
                if (_deals[i] != null && _deals[i].personalDurationHours < 0f)
                {
                    _deals[i].personalDurationHours = 0f;
                }
            }
        }
    }
}
