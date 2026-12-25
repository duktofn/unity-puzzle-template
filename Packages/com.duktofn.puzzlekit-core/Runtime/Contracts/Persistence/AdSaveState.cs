using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public sealed class AdSaveState
    {
        public string dailyBucketUtc;
        public Dictionary<string, int> rewardedClaimsToday = new Dictionary<string, int>();
        public string lastInterstitialUtc;
        public string lastRewardedUtc;
    }
}
