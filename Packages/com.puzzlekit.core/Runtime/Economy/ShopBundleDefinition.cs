using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class ShopBundleDefinition
    {
        public string id;
        public string titleKey;
        public Cost cost;
        public List<RewardGrant> grants = new List<RewardGrant>();
        public string iapProductId;
    }
}
