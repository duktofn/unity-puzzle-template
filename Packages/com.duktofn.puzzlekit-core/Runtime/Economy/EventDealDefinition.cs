using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class EventDealDefinition
    {
        public string id;
        public string titleKey;
        public bool enabled = true;
        public bool isPersonalCountdown;
        public string startUtcIso;
        public string endUtcIso;
        public float personalDurationHours = 24f;
        public List<RewardGrant> grants = new List<RewardGrant>();
        public string iapProductId;
        public Cost currencyCost;
    }
}
