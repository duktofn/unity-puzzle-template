using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class IapProductDefinition
    {
        public string productId;
        public string storeIdGoogle;
        public string storeIdApple;
        public bool isConsumable = true;
        public bool isRemoveAds;
        public string fallbackLocalizedPrice = "$0.99";
        public List<RewardGrant> grants = new List<RewardGrant>();
    }
}
