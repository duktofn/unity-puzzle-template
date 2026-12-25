using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class ItemDefinition
    {
        public string id;
        public string displayNameKey;
        public int initialCount;
        public Cost purchaseCost;
        public string rewardedAdPlacementId;
    }
}
