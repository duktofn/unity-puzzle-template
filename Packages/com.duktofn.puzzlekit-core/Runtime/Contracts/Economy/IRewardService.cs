using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public interface IRewardService
    {
        bool IsDailyEnabled { get; }
        bool IsWeeklyEnabled { get; }
        bool CanClaimDaily { get; }
        bool CanClaimWeekly { get; }
        bool CanRecoverWeeklyStreak { get; }
        int WeeklyStreakDay { get; }
        IReadOnlyList<RewardGrant> ClaimDaily();
        IReadOnlyList<RewardGrant> ClaimWeekly();
        bool TryRecoverWeeklyStreak(string source);
    }
}
