using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class AdsManager : IDisposable
    {
        private readonly AdsConfig _config;
        private readonly IAdService _adService;
        private readonly ISaveService _saveService;
        private readonly ITimeService _timeService;
        private readonly IMessageBus _messageBus;
        private readonly IAnalyticsService _analytics;
        private readonly IRemoteConfigService _remoteConfig;
        private readonly IMonotonicClock _monotonicClock;
        private readonly IDisposable _entitlementSubscription;
        private readonly Dictionary<string, DateTime> _lastPlacementUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private double _sessionStartMonotonicSeconds;
        private DateTime? _lastInterstitialUtc;
        private DateTime? _lastRewardedUtc;
        private bool _isAdShowing;

        public int SessionInterstitialCount { get; private set; }
        public int SessionRewardedCount { get; private set; }

        public AdsManager(
            AdsConfig config,
            IAdService adService,
            ISaveService saveService,
            ITimeService timeService,
            IMessageBus messageBus,
            IAnalyticsService analytics,
            IRemoteConfigService remoteConfig = null,
            IMonotonicClock monotonicClock = null)
        {
            _config = config;
            _adService = adService;
            _saveService = saveService;
            _timeService = timeService;
            _messageBus = messageBus;
            _analytics = analytics;
            _remoteConfig = remoteConfig;
            _monotonicClock = monotonicClock ?? new UnityMonotonicClock();
            _sessionStartMonotonicSeconds = _monotonicClock.RealtimeSinceStartupSeconds;
            _entitlementSubscription = _messageBus?.Subscribe<EntitlementChangedMessage>(_ => RefreshBanner());
        }

        public void Dispose()
        {
            _entitlementSubscription?.Dispose();
        }

        public bool HasRemoveAds()
        {
            if (string.IsNullOrEmpty(_config.removeAdsProductId))
            {
                return false;
            }

            return _saveService.State.entitlements.TryGetValue(_config.removeAdsProductId, out bool owned) && owned;
        }

        public void RefreshBanner()
        {
            bool enabled = GetBoolOverride("banner_enabled", _config.bannerEnabled);
            _adService.SetBannerVisible(enabled && !HasRemoveAds());
        }

        public async UniTask<AdResult> ShowInterstitialAsync(string trigger, int currentLevelIndex, CancellationToken ct)
        {
            if (_isAdShowing || HasRemoveAds())
            {
                return AdResult.SkippedByPolicy;
            }

            if (!IsTriggerAllowed(trigger))
            {
                return AdResult.SkippedByPolicy;
            }

            if (currentLevelIndex < GetIntOverride("interstitial_min_level", _config.interstitialMinLevel))
            {
                return AdResult.SkippedByPolicy;
            }

            float firstAdDelay = GetFloatOverride("first_ad_delay_seconds", _config.firstAdDelaySeconds);
            if (_monotonicClock.RealtimeSinceStartupSeconds - _sessionStartMonotonicSeconds < firstAdDelay)
            {
                return AdResult.SkippedByPolicy;
            }

            DateTime now = _timeService.UtcNow;
            DateTime? lastInterstitial = ResolveLastInterstitialUtc();
            float interCooldown = GetFloatOverride("cooldown_between_interstitials_seconds", _config.cooldownBetweenInterstitialsSeconds);
            if (lastInterstitial.HasValue && (now - lastInterstitial.Value).TotalSeconds < interCooldown)
            {
                return AdResult.SkippedByPolicy;
            }

            DateTime? lastRewarded = ResolveLastRewardedUtc();
            float afterRewardedCooldown = GetFloatOverride("cooldown_after_rewarded_seconds", _config.cooldownAfterRewardedSeconds);
            if (lastRewarded.HasValue && (now - lastRewarded.Value).TotalSeconds < afterRewardedCooldown)
            {
                return AdResult.SkippedByPolicy;
            }

            if (!_adService.IsInterstitialReady())
            {
                return AdResult.NotReady;
            }

            _isAdShowing = true;
            _messageBus.Publish(new AdVisibilityChangedMessage(true, "interstitial"));
            AdResult result;
            try
            {
                result = await _adService.ShowInterstitialAsync(trigger, ct);
            }
            finally
            {
                _isAdShowing = false;
                _messageBus.Publish(new AdVisibilityChangedMessage(false, "interstitial"));
            }

            if (result == AdResult.Completed || result == AdResult.ClosedEarly)
            {
                DateTime shownAt = _timeService.UtcNow;
                _lastInterstitialUtc = shownAt;
                _saveService.State.adState.lastInterstitialUtc = shownAt.ToString("O", CultureInfo.InvariantCulture);
                _saveService.RequestDebouncedSave(SaveReason.Transaction);
                SessionInterstitialCount++;
                _analytics.Track(
                    "ad_interstitial_shown",
                    new Dictionary<string, object>
                    {
                        { "trigger", trigger },
                        { "session_inter_count", SessionInterstitialCount }
                    });
            }

            return result;
        }

        public async UniTask<AdResult> ShowRewardedAsync(string placementId, int currentLevelIndex, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(placementId) || _isAdShowing)
            {
                return AdResult.SkippedByPolicy;
            }

            DateTime now = _timeService.UtcNow;
            EnsureDailyBucket(now);

            RewardedPlacementConfig placement = _config.FindRewardedPlacement(placementId);
            if (placement != null)
            {
                if (currentLevelIndex < placement.minLevel)
                {
                    return AdResult.SkippedByPolicy;
                }

                if (placement.dailyCap > 0 && GetDailyClaims(placementId) >= placement.dailyCap)
                {
                    return AdResult.SkippedByPolicy;
                }

                if (placement.cooldownSeconds > 0f &&
                    _lastPlacementUtc.TryGetValue(placementId, out DateTime lastPlacement) &&
                    (now - lastPlacement).TotalSeconds < placement.cooldownSeconds)
                {
                    return AdResult.SkippedByPolicy;
                }
            }

            if (HasRemoveAds() && _config.removeAdsMode == RemoveAdsMode.AdFreeWithRewardCaps)
            {
                RecordRewardedCompletion(placementId, now);
                TrackRewardedShown(placementId, true);
                return AdResult.Completed;
            }

            if (!_adService.IsRewardedReady(placementId))
            {
                return AdResult.NotReady;
            }

            _isAdShowing = true;
            _messageBus.Publish(new AdVisibilityChangedMessage(true, "rewarded"));
            AdResult result;
            try
            {
                result = await _adService.ShowRewardedAsync(placementId, ct);
            }
            finally
            {
                _isAdShowing = false;
                _messageBus.Publish(new AdVisibilityChangedMessage(false, "rewarded"));
            }

            if (result == AdResult.Completed)
            {
                RecordRewardedCompletion(placementId, _timeService.UtcNow);
                TrackRewardedShown(placementId, true);
                return AdResult.Completed;
            }

            if (result == AdResult.ClosedEarly)
            {
                TrackRewardedShown(placementId, false);
                return AdResult.ClosedEarly;
            }

            return result;
        }

        public void ResetCooldowns()
        {
            float firstAdDelay = GetFloatOverride("first_ad_delay_seconds", _config.firstAdDelaySeconds);
            _sessionStartMonotonicSeconds = _monotonicClock.RealtimeSinceStartupSeconds - Math.Max(0f, firstAdDelay) - 1d;
            _lastInterstitialUtc = null;
            _lastRewardedUtc = null;
            _lastPlacementUtc.Clear();

            AdSaveState adState = _saveService.State.adState;
            adState.lastInterstitialUtc = null;
            adState.lastRewardedUtc = null;
            adState.rewardedClaimsToday.Clear();
            _saveService.RequestDebouncedSave(SaveReason.Transaction);
        }

        private void RecordRewardedCompletion(string placementId, DateTime completedAt)
        {
            EnsureDailyBucket(completedAt);
            AdSaveState adState = _saveService.State.adState;
            adState.rewardedClaimsToday.TryGetValue(placementId, out int claims);
            adState.rewardedClaimsToday[placementId] = claims + 1;
            adState.lastRewardedUtc = completedAt.ToString("O", CultureInfo.InvariantCulture);
            _saveService.RequestDebouncedSave(SaveReason.Transaction);

            _lastRewardedUtc = completedAt;
            _lastPlacementUtc[placementId] = completedAt;
            SessionRewardedCount++;
        }

        private void TrackRewardedShown(string placementId, bool completed)
        {
            _analytics.Track(
                "ad_rewarded_shown",
                new Dictionary<string, object>
                {
                    { "placement", placementId },
                    { "completed", completed },
                    { "session_rewarded_count", SessionRewardedCount }
                });
        }

        private void EnsureDailyBucket(DateTime utcNow)
        {
            string today = utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            AdSaveState adState = _saveService.State.adState;
            if (!string.Equals(adState.dailyBucketUtc, today, StringComparison.Ordinal))
            {
                adState.dailyBucketUtc = today;
                adState.rewardedClaimsToday.Clear();
            }
        }

        private int GetDailyClaims(string placementId)
        {
            return _saveService.State.adState.rewardedClaimsToday.TryGetValue(placementId, out int claims)
                ? claims
                : 0;
        }

        private bool IsTriggerAllowed(string trigger)
        {
            for (int i = 0; i < _config.interstitialTriggers.Count; i++)
            {
                if (string.Equals(_config.interstitialTriggers[i], trigger, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private DateTime? ResolveLastInterstitialUtc()
        {
            if (_lastInterstitialUtc.HasValue)
            {
                return _lastInterstitialUtc;
            }

            if (TryParseUtc(_saveService.State.adState.lastInterstitialUtc, out DateTime parsed))
            {
                _lastInterstitialUtc = parsed;
                return parsed;
            }

            return null;
        }

        private DateTime? ResolveLastRewardedUtc()
        {
            if (_lastRewardedUtc.HasValue)
            {
                return _lastRewardedUtc;
            }

            if (TryParseUtc(_saveService.State.adState.lastRewardedUtc, out DateTime parsed))
            {
                _lastRewardedUtc = parsed;
                return parsed;
            }

            return null;
        }

        private static bool TryParseUtc(string raw, out DateTime parsed)
        {
            return DateTime.TryParse(
                raw,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out parsed);
        }

        private int GetIntOverride(string key, int fallback)
        {
            return _remoteConfig != null && _remoteConfig.TryGetOverride(key, out int value) ? value : fallback;
        }

        private float GetFloatOverride(string key, float fallback)
        {
            return _remoteConfig != null && _remoteConfig.TryGetOverride(key, out float value) ? value : fallback;
        }

        private bool GetBoolOverride(string key, bool fallback)
        {
            return _remoteConfig != null && _remoteConfig.TryGetOverride(key, out bool value) ? value : fallback;
        }
    }
}
