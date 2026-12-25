using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class DailyRewardSaveState
    {
        public string lastClaimDateUtc;
        public int claimCount;
    }
}
