using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class WeeklyRewardSaveState
    {
        public string lastClaimDateUtc;
        public int streakDay;
        public bool recoveryAvailable;
        public int brokenStreakDay;
    }
}
