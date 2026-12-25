using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "RewardConfig", menuName = "PuzzleKit/Core/Reward Config")]
    public sealed class RewardConfig : ScriptableObject
    {
        [SerializeField] private bool _dailyEnabled = true;
        [SerializeField] private List<RewardGrant> _dailyRewards = new List<RewardGrant>();

        [SerializeField] private bool _weeklyEnabled = true;
        [SerializeField] private List<WeeklyDayReward> _weeklyDays = CreateDefaultWeeklyDays();
        [SerializeField] private bool _streakRecoveryEnabled = true;
        [SerializeField] private Cost _streakRecoveryCost = new Cost("gem", 50);

        public bool DailyEnabled => _dailyEnabled;
        public IReadOnlyList<RewardGrant> DailyRewards => _dailyRewards;
        public bool WeeklyEnabled => _weeklyEnabled;
        public IReadOnlyList<WeeklyDayReward> WeeklyDays => _weeklyDays;
        public bool StreakRecoveryEnabled => _streakRecoveryEnabled;
        public Cost StreakRecoveryCost => _streakRecoveryCost;

        private static List<WeeklyDayReward> CreateDefaultWeeklyDays()
        {
            var days = new List<WeeklyDayReward>(7);
            for (var day = 1; day <= 7; day++)
            {
                days.Add(new WeeklyDayReward { dayNumber = day });
            }

            return days;
        }
    }
}
