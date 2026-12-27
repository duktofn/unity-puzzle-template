using System;
using System.Collections.Generic;
using System.Globalization;

namespace PuzzleKit.Core
{
    public sealed class SessionTracker
    {
        private readonly IAnalyticsService _analytics;
        private readonly ISaveService _saveService;
        private readonly float _backgroundTimeoutSeconds;
        private readonly Func<DateTime> _utcNowProvider;
        private readonly Func<int> _interstitialCountProvider;
        private readonly Func<int> _rewardedCountProvider;
        private readonly IMonotonicClock _monotonicClock;
        private DateTime _sessionStartUtc;
        private double _sessionStartMonotonic;
        private DateTime? _pausedUtc;
        private double? _pausedMonotonic;
        private int _sessionStartInterCount;
        private int _sessionStartRewardedCount;

        public bool IsSessionActive { get; private set; }
        public int SessionCount { get; private set; }

        public SessionTracker(
            IAnalyticsService analytics,
            ISaveService saveService,
            float backgroundTimeoutSeconds = 30f,
            Func<DateTime> utcNowProvider = null,
            Func<int> interstitialCountProvider = null,
            Func<int> rewardedCountProvider = null,
            IMonotonicClock monotonicClock = null)
        {
            _analytics = analytics;
            _saveService = saveService;
            _backgroundTimeoutSeconds = backgroundTimeoutSeconds;
            _utcNowProvider = utcNowProvider ?? (() => DateTime.UtcNow);
            _interstitialCountProvider = interstitialCountProvider;
            _rewardedCountProvider = rewardedCountProvider;
            _monotonicClock = monotonicClock ?? (utcNowProvider == null ? new UnityMonotonicClock() : null);
        }

        public void StartSession()
        {
            DateTime now = _utcNowProvider();
            PlayerSaveState state = _saveService.State;

            if (string.IsNullOrEmpty(state.firstLoginUtc) || !TryParseUtc(state.firstLoginUtc, out DateTime firstLogin))
            {
                firstLogin = now;
                state.firstLoginUtc = now.ToString("O", CultureInfo.InvariantCulture);
            }

            int daysSinceInstall = (int)Math.Max(0, (now.Date - firstLogin.Date).TotalDays);
            state.lastLoginUtc = now.ToString("O", CultureInfo.InvariantCulture);

            _sessionStartUtc = now;
            _sessionStartMonotonic = _monotonicClock != null ? _monotonicClock.RealtimeSinceStartupSeconds : 0d;
            _pausedUtc = null;
            _pausedMonotonic = null;
            _sessionStartInterCount = _interstitialCountProvider != null ? _interstitialCountProvider() : 0;
            _sessionStartRewardedCount = _rewardedCountProvider != null ? _rewardedCountProvider() : 0;
            IsSessionActive = true;
            SessionCount++;

            _analytics.Track(
                "session_start",
                new Dictionary<string, object>
                {
                    { "first_login_utc", state.firstLoginUtc },
                    { "last_login_utc", state.lastLoginUtc },
                    { "days_since_install", daysSinceInstall }
                });
        }

        public void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (IsSessionActive && !_pausedUtc.HasValue)
                {
                    _pausedUtc = _utcNowProvider();
                    if (_monotonicClock != null)
                    {
                        _pausedMonotonic = _monotonicClock.RealtimeSinceStartupSeconds;
                    }
                }

                return;
            }

            if (!IsSessionActive)
            {
                StartSession();
                return;
            }

            if (!_pausedUtc.HasValue)
            {
                return;
            }

            DateTime pausedAt = _pausedUtc.Value;
            double? pausedMonotonic = _pausedMonotonic;
            _pausedUtc = null;
            _pausedMonotonic = null;

            double backgroundSeconds = _monotonicClock != null && pausedMonotonic.HasValue
                ? _monotonicClock.RealtimeSinceStartupSeconds - pausedMonotonic.Value
                : (_utcNowProvider() - pausedAt).TotalSeconds;
            if (backgroundSeconds >= _backgroundTimeoutSeconds)
            {
                EndSessionAt(pausedAt, pausedMonotonic);
                StartSession();
            }
        }

        public void EndSession()
        {
            if (!IsSessionActive)
            {
                return;
            }

            EndSessionAt(_utcNowProvider(), _monotonicClock?.RealtimeSinceStartupSeconds);
        }

        private void EndSessionAt(DateTime endUtc, double? endMonotonic)
        {
            double durationSeconds = _monotonicClock != null && endMonotonic.HasValue
                ? Math.Max(0d, endMonotonic.Value - _sessionStartMonotonic)
                : Math.Max(0d, (endUtc - _sessionStartUtc).TotalSeconds);
            int currentInter = _interstitialCountProvider != null ? _interstitialCountProvider() : 0;
            int currentRewarded = _rewardedCountProvider != null ? _rewardedCountProvider() : 0;
            int interCount = Math.Max(0, currentInter - _sessionStartInterCount);
            int rewardedCount = Math.Max(0, currentRewarded - _sessionStartRewardedCount);

            IsSessionActive = false;
            _pausedUtc = null;
            _pausedMonotonic = null;

            _analytics.Track(
                "session_end",
                new Dictionary<string, object>
                {
                    { "duration_sec", durationSeconds },
                    { "inter_count", interCount },
                    { "rewarded_count", rewardedCount }
                });
        }

        private static bool TryParseUtc(string raw, out DateTime parsed)
        {
            return DateTime.TryParse(
                raw,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out parsed);
        }
    }
}
