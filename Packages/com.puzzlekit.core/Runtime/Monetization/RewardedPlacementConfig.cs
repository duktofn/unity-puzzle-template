using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class RewardedPlacementConfig
    {
        public string placementId;
        public int minLevel;
        public int dailyCap;
        public float cooldownSeconds;
        public List<RewardGrant> rewards = new List<RewardGrant>();
    }
}
