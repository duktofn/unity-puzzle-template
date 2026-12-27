using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class EventDealService : IEventDealService
    {
        private readonly EventDealConfig _config;
        private readonly ITimeService _timeService;
        private readonly ISaveService _saveService;
        private readonly IRemoteConfigService _remoteConfig;

        public EventDealService(
            EventDealConfig config,
            ITimeService timeService,
            ISaveService saveService,
            IRemoteConfigService remoteConfig = null)
        {
            _config = config;
            _timeService = timeService;
            _saveService = saveService;
            _remoteConfig = remoteConfig;
        }

        public IReadOnlyList<ActiveEventDeal> GetActiveDeals()
        {
            if (_config == null || _config.Deals == null || _config.Deals.Count == 0)
            {
                return Array.Empty<ActiveEventDeal>();
            }

            var nowUtc = _timeService.UtcNow;
            var isVerified = _timeService.IsTimeVerified;
            var savedDeals = _saveService.State.activeDeals;
            var result = new List<ActiveEventDeal>();

            for (var i = 0; i < _config.Deals.Count; i++)
            {
                var deal = _config.Deals[i];
                if (deal == null || string.IsNullOrEmpty(deal.id) || !IsDealEnabled(deal))
                {
                    continue;
                }

                savedDeals.TryGetValue(deal.id, out var saveState);

                if (deal.isPersonalCountdown)
                {
                    if (!isVerified ||
                        saveState == null ||
                        deal.personalDurationHours <= 0f ||
                        !TryParseUtc(saveState.unlockedUtc, out var unlockedUtc))
                    {
                        continue;
                    }

                    var endsAtUtc = unlockedUtc.AddHours(deal.personalDurationHours);
                    if (TryGetRemoteEndUtc(deal.id, out var remoteEndUtc))
                    {
                        endsAtUtc = remoteEndUtc;
                    }

                    if (nowUtc >= unlockedUtc && nowUtc < endsAtUtc)
                    {
                        result.Add(new ActiveEventDeal(deal.id, deal.titleKey, endsAtUtc, true, saveState.claimed));
                    }

                    continue;
                }

                if (!isVerified || !TryParseUtc(deal.startUtcIso, out var startUtc))
                {
                    continue;
                }

                DateTime windowEndUtc;
                if (!TryGetRemoteEndUtc(deal.id, out windowEndUtc) &&
                    !TryParseUtc(deal.endUtcIso, out windowEndUtc))
                {
                    continue;
                }

                if (nowUtc >= startUtc && nowUtc < windowEndUtc)
                {
                    var isClaimed = saveState != null && saveState.claimed;
                    result.Add(new ActiveEventDeal(deal.id, deal.titleKey, windowEndUtc, false, isClaimed));
                }
            }

            return result;
        }

        public bool TryUnlockPersonalDeal(string dealId)
        {
            if (!_timeService.IsTimeVerified ||
                string.IsNullOrEmpty(dealId) ||
                _config == null ||
                !_config.TryGetDeal(dealId, out var deal) ||
                !deal.isPersonalCountdown ||
                deal.personalDurationHours <= 0f ||
                !IsDealEnabled(deal))
            {
                return false;
            }

            var savedDeals = _saveService.State.activeDeals;
            if (savedDeals.TryGetValue(dealId, out var existing) &&
                existing != null &&
                (existing.claimed || !string.IsNullOrEmpty(existing.unlockedUtc)))
            {
                return false;
            }

            savedDeals[dealId] = new DealSaveState
            {
                unlockedUtc = _timeService.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                claimed = false
            };

            _saveService.SaveAsync(SaveReason.Transaction, CancellationToken.None).Forget();
            return true;
        }

        public void MarkDealClaimed(string dealId)
        {
            if (string.IsNullOrEmpty(dealId))
            {
                return;
            }

            var savedDeals = _saveService.State.activeDeals;
            if (!savedDeals.TryGetValue(dealId, out var saveState) || saveState == null)
            {
                saveState = new DealSaveState();
                savedDeals[dealId] = saveState;
            }

            if (saveState.claimed)
            {
                return;
            }

            saveState.claimed = true;
            _saveService.SaveAsync(SaveReason.RewardClaim, CancellationToken.None).Forget();
        }

        private bool IsDealEnabled(EventDealDefinition deal)
        {
            if (_remoteConfig != null &&
                _remoteConfig.TryGetOverride<bool>($"event.{deal.id}.enabled", out var enabledOverride))
            {
                return enabledOverride;
            }

            return deal.enabled;
        }

        private bool TryGetRemoteEndUtc(string dealId, out DateTime endUtc)
        {
            if (_remoteConfig != null &&
                _remoteConfig.TryGetOverride<string>($"event.{dealId}.endUtc", out var endUtcIso) &&
                TryParseUtc(endUtcIso, out endUtc))
            {
                return true;
            }

            endUtc = default;
            return false;
        }

        private static bool TryParseUtc(string isoUtc, out DateTime utc)
        {
            if (string.IsNullOrWhiteSpace(isoUtc))
            {
                utc = default;
                return false;
            }

            if (DateTimeOffset.TryParse(
                    isoUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                utc = parsed.UtcDateTime;
                return true;
            }

            utc = default;
            return false;
        }
    }
}
