using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class RewardService : IRewardService
    {
        private const string DateFormat = "yyyy-MM-dd";
        private const string RewardedAdSource = "rewarded_ad";

        private readonly RewardConfig _config;
        private readonly TimeConfig _timeConfig;
        private readonly ITimeService _timeService;
        private readonly ISaveService _saveService;
        private readonly IEconomyService _economyService;
        private readonly IInventoryService _inventoryService;
        private readonly IAnalyticsService _analytics;

        public bool IsDailyEnabled => _config != null && _config.DailyEnabled;

        public bool IsWeeklyEnabled =>
            _config != null &&
            _config.WeeklyEnabled &&
            _config.WeeklyDays != null &&
            _config.WeeklyDays.Count > 0;

        public bool CanClaimDaily
        {
            get
            {
                if (!IsDailyEnabled || !_timeService.IsTimeVerified)
                {
                    return false;
                }

                var dailyState = _saveService.State.dailyState;
                if (!TryParseDate(dailyState.lastClaimDateUtc, out var lastClaimDate))
                {
                    return true;
                }

                return GetCurrentRewardDateUtc() > lastClaimDate;
            }
        }

        public bool CanClaimWeekly
        {
            get
            {
                if (!IsWeeklyEnabled || !_timeService.IsTimeVerified)
                {
                    return false;
                }

                SyncWeeklyBreakState();
                var weeklyState = _saveService.State.weeklyState;
                if (!TryParseDate(weeklyState.lastClaimDateUtc, out var lastClaimDate))
                {
                    return true;
                }

                return GetCurrentRewardDateUtc() > lastClaimDate;
            }
        }

        public bool CanRecoverWeeklyStreak
        {
            get
            {
                if (!IsWeeklyEnabled || !_timeService.IsTimeVerified || !_config.StreakRecoveryEnabled)
                {
                    return false;
                }

                SyncWeeklyBreakState();
                var weeklyState = _saveService.State.weeklyState;
                return weeklyState.recoveryAvailable && weeklyState.brokenStreakDay > 0;
            }
        }

        public int WeeklyStreakDay
        {
            get
            {
                if (IsWeeklyEnabled && _timeService.IsTimeVerified)
                {
                    SyncWeeklyBreakState();
                }

                return _saveService.State.weeklyState.streakDay;
            }
        }

        public RewardService(
            RewardConfig config,
            TimeConfig timeConfig,
            ITimeService timeService,
            ISaveService saveService,
            IEconomyService economyService,
            IInventoryService inventoryService,
            IAnalyticsService analytics = null)
        {
            _config = config;
            _timeConfig = timeConfig;
            _timeService = timeService;
            _saveService = saveService;
            _economyService = economyService;
            _inventoryService = inventoryService;
            _analytics = analytics;
        }

        public IReadOnlyList<RewardGrant> ClaimDaily()
        {
            if (!CanClaimDaily)
            {
                return Array.Empty<RewardGrant>();
            }

            var dailyState = _saveService.State.dailyState;
            var grants = _config.DailyRewards ?? Array.Empty<RewardGrant>();

            using (_saveService.BeginSaveBatch())
            {
                dailyState.lastClaimDateUtc = FormatDate(GetCurrentRewardDateUtc());
                dailyState.claimCount++;

                ApplyGrants(grants, "daily_reward");

                _analytics?.Track("daily_reward_claimed", new Dictionary<string, object>
                {
                    { "claim_count", dailyState.claimCount }
                });

                _saveService.SaveAsync(SaveReason.RewardClaim, CancellationToken.None).Forget();
            }

            return grants;
        }

        public IReadOnlyList<RewardGrant> ClaimWeekly()
        {
            if (!CanClaimWeekly)
            {
                return Array.Empty<RewardGrant>();
            }

            var today = GetCurrentRewardDateUtc();
            var weeklyState = _saveService.State.weeklyState;
            var totalDays = _config.WeeklyDays.Count;

            int nextDay;
            if (TryParseDate(weeklyState.lastClaimDateUtc, out var lastClaimDate) &&
                (today - lastClaimDate).Days == 1 &&
                weeklyState.streakDay > 0)
            {
                nextDay = (weeklyState.streakDay % totalDays) + 1;
            }
            else
            {
                nextDay = 1;
            }

            var grants = GetWeeklyGrantsForDay(nextDay);

            using (_saveService.BeginSaveBatch())
            {
                weeklyState.streakDay = nextDay;
                weeklyState.lastClaimDateUtc = FormatDate(today);
                weeklyState.recoveryAvailable = false;
                weeklyState.brokenStreakDay = 0;

                ApplyGrants(grants, "weekly_reward");

                _analytics?.Track("weekly_reward_claimed", new Dictionary<string, object>
                {
                    { "streak_day", nextDay }
                });

                _saveService.SaveAsync(SaveReason.RewardClaim, CancellationToken.None).Forget();
            }

            return grants;
        }

        public bool TryRecoverWeeklyStreak(string source)
        {
            if (!CanRecoverWeeklyStreak)
            {
                return false;
            }

            var isAdVerified = string.Equals(source, RewardedAdSource, StringComparison.OrdinalIgnoreCase);
            var recoveryCost = _config.StreakRecoveryCost;
            var requiresSpend = !isAdVerified && !string.IsNullOrEmpty(recoveryCost.currencyId) && recoveryCost.amount > 0;
            if (requiresSpend && !_economyService.CanAfford(recoveryCost))
            {
                return false;
            }

            var weeklyState = _saveService.State.weeklyState;
            using (_saveService.BeginSaveBatch())
            {
                if (requiresSpend && !_economyService.TrySpend(recoveryCost, source ?? "weekly_streak_recovery"))
                {
                    return false;
                }

                weeklyState.streakDay = weeklyState.brokenStreakDay;
                weeklyState.brokenStreakDay = 0;
                weeklyState.recoveryAvailable = false;
                weeklyState.lastClaimDateUtc = FormatDate(GetCurrentRewardDateUtc().AddDays(-1));

                _analytics?.Track("weekly_streak_recovered", new Dictionary<string, object>
                {
                    { "restored_streak_day", weeklyState.streakDay },
                    { "source", source ?? string.Empty }
                });

                _saveService.SaveAsync(SaveReason.RewardClaim, CancellationToken.None).Forget();
            }

            return true;
        }

        private void SyncWeeklyBreakState()
        {
            var weeklyState = _saveService.State.weeklyState;
            if (!TryParseDate(weeklyState.lastClaimDateUtc, out var lastClaimDate))
            {
                return;
            }

            var daysSinceLastClaim = (GetCurrentRewardDateUtc() - lastClaimDate).Days;
            if (daysSinceLastClaim < 2 || weeklyState.streakDay <= 0)
            {
                return;
            }

            if (_config.StreakRecoveryEnabled &&
                weeklyState.streakDay > 0 &&
                (weeklyState.streakDay % _config.WeeklyDays.Count) != 0)
            {
                weeklyState.recoveryAvailable = true;
                weeklyState.brokenStreakDay = weeklyState.streakDay;
            }
            else
            {
                weeklyState.recoveryAvailable = false;
                weeklyState.brokenStreakDay = 0;
            }

            weeklyState.streakDay = 0;
        }

        private IReadOnlyList<RewardGrant> GetWeeklyGrantsForDay(int dayNumber)
        {
            var days = _config.WeeklyDays;
            for (var i = 0; i < days.Count; i++)
            {
                var entry = days[i];
                if (entry != null && entry.dayNumber == dayNumber)
                {
                    return entry.grants ?? (IReadOnlyList<RewardGrant>)Array.Empty<RewardGrant>();
                }
            }

            var fallbackIndex = Math.Clamp(dayNumber - 1, 0, days.Count - 1);
            var fallback = days[fallbackIndex];
            return fallback != null && fallback.grants != null
                ? fallback.grants
                : Array.Empty<RewardGrant>();
        }

        private void ApplyGrants(IReadOnlyList<RewardGrant> grants, string source)
        {
            for (var i = 0; i < grants.Count; i++)
            {
                var grant = grants[i];
                if (grant.amount <= 0 || string.IsNullOrEmpty(grant.targetId))
                {
                    continue;
                }

                if (grant.isCurrency)
                {
                    _economyService.Grant(grant.targetId, grant.amount, source);
                }
                else
                {
                    _inventoryService.Add(grant.targetId, grant.amount, source);
                }
            }
        }

        private DateTime GetCurrentRewardDateUtc()
        {
            var offsetHours = _timeConfig != null ? _timeConfig.ResetHourOffsetUtc : 0;
            return _timeService.UtcNow.AddHours(-offsetHours).Date;
        }

        private static bool TryParseDate(string value, out DateTime date)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                date = default;
                return false;
            }

            return DateTime.TryParseExact(
                value,
                DateFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out date);
        }

        private static string FormatDate(DateTime date)
        {
            return date.ToString(DateFormat, CultureInfo.InvariantCulture);
        }
    }
}
