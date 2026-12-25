using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public struct RewardGrant
    {
        public string targetId;
        public int amount;
        public bool isCurrency;

        public RewardGrant(string targetId, int amount, bool isCurrency)
        {
            this.targetId = targetId;
            this.amount = amount;
            this.isCurrency = isCurrency;
        }
    }
}
