using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class WeeklyDayReward
    {
        public int dayNumber;
        public List<RewardGrant> grants = new List<RewardGrant>();
    }
}
