using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using Unity.Services.LevelPlay;
using LevelPlaySdk = Unity.Services.LevelPlay.LevelPlay;

namespace PuzzleKit.Adapters.LevelPlay
{
    public sealed class LevelPlayAdService : IAdService, IDisposable
    {
        private readonly LevelPlayConfig _config;
        private readonly AdsConfig _adsConfig;
        private readonly IAnalyticsService _analytics;
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();

        private LevelPlayRewardedAd _rewardedAd;
        private LevelPlayInterstitialAd _interstitialAd;
        private LevelPlayBannerAd _bannerAd;
        private UniTaskCompletionSource<bool> _initTcs;
        private UniTaskCompletionSource<AdResult> _rewardedTcs;
        private UniTaskCompletionSource<AdResult> _interstitialTcs;
        private bool _initListenersSubscribed;
        private bool _isInitialized;
        private bool _rewardEarned;
        private int _rewardedShowGeneration;
        private int _rewardEarnedGeneration = -1;
        private bool _isLoadingRewarded;
        private bool _isLoadingInterstitial;
        private bool _isLoadingBanner;
        private int _rewardedRetryAttempt;
        private int _interstitialRetryAttempt;
        private int _bannerRetryAttempt;
        private bool _rewardedRetryScheduled;
        private bool _interstitialRetryScheduled;
        private bool _bannerRetryScheduled;
        private bool _bannerLoaded;
        private bool _bannerDesiredVisible;
        private bool _disposed;

        public LevelPlayAdService(
            LevelPlayConfig config,
            AdsConfig adsConfig,
            IAnalyticsService analytics = null)
        {
            _config = config;
            _adsConfig = adsConfig;
            _analytics = analytics;
        }

        public async UniTask InitializeAsync(CancellationToken ct)
        {
            if (_isInitialized || _disposed)
            {
                return;
            }

            if (_initTcs == null)
            {
                LevelPlayPrivacySettings.SetCOPPA(_adsConfig.childDirected);

#if PUZZLEKIT_DEBUG || DEBUG || UNITY_EDITOR
                if (_config.enableTestSuiteInDev)
                {
                    LevelPlaySdk.SetMetaData("is_test_suite", "enable");
                }
#endif

                _initTcs = new UniTaskCompletionSource<bool>();
                SubscribeInitListeners();
                LevelPlaySdk.Init(_config.ActiveAppKey);
            }

            await _initTcs.Task.AttachExternalCancellation(ct);
        }

        public bool IsRewardedReady(string placementId)
        {
            if (_rewardedAd == null || !_rewardedAd.IsAdReady())
            {
                return false;
            }

            return string.IsNullOrEmpty(placementId) || !LevelPlayRewardedAd.IsPlacementCapped(placementId);
        }

        public bool IsInterstitialReady()
        {
            return _interstitialAd != null && _interstitialAd.IsAdReady();
        }

        public async UniTask<AdResult> ShowRewardedAsync(string placementId, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                return AdResult.Canceled;
            }

            if (!IsRewardedReady(placementId))
            {
                LoadRewarded();
                return AdResult.NotReady;
            }

            if (_rewardedTcs != null)
            {
                return AdResult.Failed;
            }

            _rewardedShowGeneration++;
            _rewardEarned = false;
            _rewardEarnedGeneration = -1;
            _rewardedTcs = new UniTaskCompletionSource<AdResult>();

            try
            {
                using (ct.Register(() => _rewardedTcs?.TrySetResult(AdResult.Canceled)))
                {
                    if (ct.IsCancellationRequested)
                    {
                        return AdResult.Canceled;
                    }

                    if (string.IsNullOrEmpty(placementId))
                    {
                        _rewardedAd.ShowAd();
                    }
                    else
                    {
                        _rewardedAd.ShowAd(placementName: placementId);
                    }

                    return await _rewardedTcs.Task;
                }
            }
            finally
            {
                _rewardedTcs = null;
            }
        }

        public async UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
            {
                return AdResult.Canceled;
            }

            if (!IsInterstitialReady())
            {
                LoadInterstitial();
                return AdResult.NotReady;
            }

            if (_interstitialTcs != null)
            {
                return AdResult.Failed;
            }

            _interstitialTcs = new UniTaskCompletionSource<AdResult>();

            try
            {
                using (ct.Register(() => _interstitialTcs?.TrySetResult(AdResult.Canceled)))
                {
                    if (ct.IsCancellationRequested)
                    {
                        return AdResult.Canceled;
                    }

                    if (string.IsNullOrEmpty(trigger))
                    {
                        _interstitialAd.ShowAd();
                    }
                    else
                    {
                        _interstitialAd.ShowAd(placementName: trigger);
                    }

                    return await _interstitialTcs.Task;
                }
            }
            finally
            {
                _interstitialTcs = null;
            }
        }

        public void SetBannerVisible(bool visible)
        {
            _bannerDesiredVisible = visible;
            if (visible)
            {
                EnsureBannerCreated();
                if (_bannerAd != null && !_bannerLoaded && !_isLoadingBanner && !_bannerRetryScheduled)
                {
                    _bannerRetryAttempt = 0;
                    LoadBanner();
                }
            }

            if (_bannerAd == null || !_bannerLoaded)
            {
                return;
            }

            if (visible)
            {
                _bannerAd.ShowAd();
                _bannerAd.ResumeAutoRefresh();
            }
            else
            {
                _bannerAd.HideAd();
                _bannerAd.PauseAutoRefresh();
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _disposeCts.Cancel();
            _disposeCts.Dispose();
            UnsubscribeInitListeners();

            if (_rewardedAd != null)
            {
                _rewardedAd.OnAdLoaded -= HandleRewardedLoaded;
                _rewardedAd.OnAdLoadFailed -= HandleRewardedLoadFailed;
                _rewardedAd.OnAdRewarded -= HandleRewardedEarned;
                _rewardedAd.OnAdClosed -= HandleRewardedClosed;
                _rewardedAd.OnAdDisplayFailed -= HandleRewardedDisplayFailed;
                _rewardedAd.OnAdImpressionDataReady -= HandleImpressionDataReady;
                _rewardedAd.DestroyAd();
                _rewardedAd = null;
            }

            if (_interstitialAd != null)
            {
                _interstitialAd.OnAdLoaded -= HandleInterstitialLoaded;
                _interstitialAd.OnAdLoadFailed -= HandleInterstitialLoadFailed;
                _interstitialAd.OnAdClosed -= HandleInterstitialClosed;
                _interstitialAd.OnAdDisplayFailed -= HandleInterstitialDisplayFailed;
                _interstitialAd.OnAdImpressionDataReady -= HandleImpressionDataReady;
                _interstitialAd.DestroyAd();
                _interstitialAd = null;
            }

            if (_bannerAd != null)
            {
                _bannerAd.OnAdLoaded -= HandleBannerLoaded;
                _bannerAd.OnAdLoadFailed -= HandleBannerLoadFailed;
                _bannerAd.OnAdImpressionDataReady -= HandleImpressionDataReady;
                _bannerAd.DestroyAd();
                _bannerAd = null;
            }

            UniTaskCompletionSource<bool> initTcs = _initTcs;
            _initTcs = null;
            initTcs?.TrySetCanceled();
            _rewardedTcs?.TrySetResult(AdResult.Canceled);
            _interstitialTcs?.TrySetResult(AdResult.Canceled);
        }

        private void SubscribeInitListeners()
        {
            if (_initListenersSubscribed)
            {
                return;
            }

            LevelPlaySdk.OnInitSuccess += HandleInitSuccess;
            LevelPlaySdk.OnInitFailed += HandleInitFailed;
            _initListenersSubscribed = true;
        }

        private void UnsubscribeInitListeners()
        {
            if (!_initListenersSubscribed)
            {
                return;
            }

            LevelPlaySdk.OnInitSuccess -= HandleInitSuccess;
            LevelPlaySdk.OnInitFailed -= HandleInitFailed;
            _initListenersSubscribed = false;
        }

        private void HandleInitSuccess(LevelPlayConfiguration configuration)
        {
            UniTask.Post(() =>
            {
                UnsubscribeInitListeners();
                if (_disposed || _isInitialized)
                {
                    return;
                }

                _isInitialized = true;
                CreateAds();
                UniTaskCompletionSource<bool> initTcs = _initTcs;
                _initTcs = null;
                initTcs?.TrySetResult(true);
            });
        }

        private void HandleInitFailed(LevelPlayInitError error)
        {
            UniTask.Post(() =>
            {
                UnsubscribeInitListeners();
                if (_disposed)
                {
                    return;
                }

                UniTaskCompletionSource<bool> initTcs = _initTcs;
                _initTcs = null;
                initTcs?.TrySetResult(false);
            });
        }

        private void CreateAds()
        {
            string rewardedId = _config.ActiveRewardedAdUnitId;
            if (!string.IsNullOrEmpty(rewardedId))
            {
                _rewardedAd = new LevelPlayRewardedAd(rewardedId);
                _rewardedAd.OnAdLoaded += HandleRewardedLoaded;
                _rewardedAd.OnAdLoadFailed += HandleRewardedLoadFailed;
                _rewardedAd.OnAdRewarded += HandleRewardedEarned;
                _rewardedAd.OnAdClosed += HandleRewardedClosed;
                _rewardedAd.OnAdDisplayFailed += HandleRewardedDisplayFailed;
                _rewardedAd.OnAdImpressionDataReady += HandleImpressionDataReady;
                LoadRewarded();
            }

            string interstitialId = _config.ActiveInterstitialAdUnitId;
            if (!string.IsNullOrEmpty(interstitialId))
            {
                _interstitialAd = new LevelPlayInterstitialAd(interstitialId);
                _interstitialAd.OnAdLoaded += HandleInterstitialLoaded;
                _interstitialAd.OnAdLoadFailed += HandleInterstitialLoadFailed;
                _interstitialAd.OnAdClosed += HandleInterstitialClosed;
                _interstitialAd.OnAdDisplayFailed += HandleInterstitialDisplayFailed;
                _interstitialAd.OnAdImpressionDataReady += HandleImpressionDataReady;
                LoadInterstitial();
            }

            if (_bannerDesiredVisible)
            {
                EnsureBannerCreated();
            }
        }

        private void EnsureBannerCreated()
        {
            if (_bannerAd != null || !_isInitialized || _disposed || !_config.enableBanner)
            {
                return;
            }

            string bannerId = _config.ActiveBannerAdUnitId;
            if (string.IsNullOrEmpty(bannerId))
            {
                return;
            }

            LevelPlayBannerAd.Config bannerConfig = new LevelPlayBannerAd.Config.Builder()
                .SetSize(LevelPlayAdSize.BANNER)
                .SetPosition(LevelPlayBannerPosition.BottomCenter)
                .SetDisplayOnLoad(false)
                .SetRespectSafeArea(true)
                .Build();
            _bannerAd = new LevelPlayBannerAd(bannerId, bannerConfig);
            _bannerAd.OnAdLoaded += HandleBannerLoaded;
            _bannerAd.OnAdLoadFailed += HandleBannerLoadFailed;
            _bannerAd.OnAdImpressionDataReady += HandleImpressionDataReady;
            LoadBanner();
        }

        private void LoadBanner()
        {
            if (_bannerAd == null || _isLoadingBanner || _bannerLoaded || _disposed)
            {
                return;
            }

            _isLoadingBanner = true;
            _bannerAd.LoadAd();
        }

        private void LoadRewarded()
        {
            if (_rewardedAd == null || _isLoadingRewarded || _disposed || _rewardedAd.IsAdReady())
            {
                return;
            }

            _isLoadingRewarded = true;
            _rewardedAd.LoadAd();
        }

        private void LoadInterstitial()
        {
            if (_interstitialAd == null || _isLoadingInterstitial || _disposed || _interstitialAd.IsAdReady())
            {
                return;
            }

            _isLoadingInterstitial = true;
            _interstitialAd.LoadAd();
        }

        private void HandleRewardedLoaded(LevelPlayAdInfo adInfo)
        {
            _isLoadingRewarded = false;
            _rewardedRetryAttempt = 0;
        }

        private void HandleRewardedLoadFailed(LevelPlayAdError error)
        {
            _isLoadingRewarded = false;
            ScheduleRewardedRetryAsync().Forget();
        }

        private async UniTaskVoid ScheduleRewardedRetryAsync()
        {
            if (_disposed || _rewardedRetryScheduled)
            {
                return;
            }

            _rewardedRetryScheduled = true;
            bool shouldLoad = false;
            try
            {
                double delaySeconds = Math.Min(32d, Math.Pow(2d, Math.Min(_rewardedRetryAttempt + 1, 5)));
                _rewardedRetryAttempt++;
                bool canceled = await UniTask
                    .Delay(TimeSpan.FromSeconds(delaySeconds), DelayType.Realtime, cancellationToken: _disposeCts.Token)
                    .SuppressCancellationThrow();
                shouldLoad = !canceled && !_disposed && _rewardedAd != null && !_rewardedAd.IsAdReady();
            }
            finally
            {
                _rewardedRetryScheduled = false;
            }

            if (shouldLoad)
            {
                LoadRewarded();
            }
        }

        private void HandleRewardedEarned(LevelPlayAdInfo adInfo, LevelPlayReward reward)
        {
            if (_rewardedTcs != null)
            {
                _rewardEarned = true;
                _rewardEarnedGeneration = _rewardedShowGeneration;
            }
        }

        private void HandleRewardedClosed(LevelPlayAdInfo adInfo)
        {
            bool earnedForCurrentShow = _rewardEarned && _rewardEarnedGeneration == _rewardedShowGeneration;
            AdResult result = earnedForCurrentShow ? AdResult.Completed : AdResult.ClosedEarly;
            _rewardEarned = false;
            _rewardEarnedGeneration = -1;
            _rewardedTcs?.TrySetResult(result);
            LoadRewarded();
        }

        private void HandleRewardedDisplayFailed(LevelPlayAdInfo adInfo, LevelPlayAdError error)
        {
            _rewardEarned = false;
            _rewardEarnedGeneration = -1;
            _rewardedTcs?.TrySetResult(AdResult.Failed);
            LoadRewarded();
        }

        private void HandleInterstitialLoaded(LevelPlayAdInfo adInfo)
        {
            _isLoadingInterstitial = false;
            _interstitialRetryAttempt = 0;
        }

        private void HandleInterstitialLoadFailed(LevelPlayAdError error)
        {
            _isLoadingInterstitial = false;
            ScheduleInterstitialRetryAsync().Forget();
        }

        private async UniTaskVoid ScheduleInterstitialRetryAsync()
        {
            if (_disposed || _interstitialRetryScheduled)
            {
                return;
            }

            _interstitialRetryScheduled = true;
            bool shouldLoad = false;
            try
            {
                double delaySeconds = Math.Min(32d, Math.Pow(2d, Math.Min(_interstitialRetryAttempt + 1, 5)));
                _interstitialRetryAttempt++;
                bool canceled = await UniTask
                    .Delay(TimeSpan.FromSeconds(delaySeconds), DelayType.Realtime, cancellationToken: _disposeCts.Token)
                    .SuppressCancellationThrow();
                shouldLoad = !canceled && !_disposed && _interstitialAd != null && !_interstitialAd.IsAdReady();
            }
            finally
            {
                _interstitialRetryScheduled = false;
            }

            if (shouldLoad)
            {
                LoadInterstitial();
            }
        }

        private void HandleInterstitialClosed(LevelPlayAdInfo adInfo)
        {
            _interstitialTcs?.TrySetResult(AdResult.Completed);
            LoadInterstitial();
        }

        private void HandleInterstitialDisplayFailed(LevelPlayAdInfo adInfo, LevelPlayAdError error)
        {
            _interstitialTcs?.TrySetResult(AdResult.Failed);
            LoadInterstitial();
        }

        private void HandleBannerLoaded(LevelPlayAdInfo adInfo)
        {
            _isLoadingBanner = false;
            _bannerLoaded = true;
            _bannerRetryAttempt = 0;
            if (_bannerDesiredVisible)
            {
                _bannerAd.ShowAd();
                _bannerAd.ResumeAutoRefresh();
            }
            else
            {
                _bannerAd.HideAd();
                _bannerAd.PauseAutoRefresh();
            }
        }

        private void HandleBannerLoadFailed(LevelPlayAdError error)
        {
            _isLoadingBanner = false;
            if (_bannerDesiredVisible && !_disposed)
            {
                ScheduleBannerRetryAsync().Forget();
            }
        }

        private async UniTaskVoid ScheduleBannerRetryAsync()
        {
            if (_disposed || _bannerRetryScheduled || !_bannerDesiredVisible)
            {
                return;
            }

            _bannerRetryScheduled = true;
            bool shouldLoad = false;
            try
            {
                double delaySeconds = Math.Min(32d, Math.Pow(2d, Math.Min(_bannerRetryAttempt + 1, 5)));
                _bannerRetryAttempt++;
                bool canceled = await UniTask
                    .Delay(TimeSpan.FromSeconds(delaySeconds), DelayType.Realtime, cancellationToken: _disposeCts.Token)
                    .SuppressCancellationThrow();
                shouldLoad = !canceled && !_disposed && _bannerDesiredVisible && _bannerAd != null;
            }
            finally
            {
                _bannerRetryScheduled = false;
            }

            if (shouldLoad)
            {
                LoadBanner();
            }
        }

        private void HandleImpressionDataReady(LevelPlayImpressionData data)
        {
            if (data == null || _analytics == null)
            {
                return;
            }

            string adNetwork = data.AdNetwork ?? string.Empty;
            string adFormat = data.AdFormat ?? string.Empty;
            string instanceName = data.InstanceName ?? string.Empty;
            string placement = data.Placement ?? string.Empty;
            double revenue = data.Revenue ?? 0d;

            UniTask.Post(() =>
            {
                if (_disposed)
                {
                    return;
                }

                _analytics.Track(
                    "ad_impression",
                    new Dictionary<string, object>
                    {
                        { "ad_platform", "LevelPlay" },
                        { "ad_source", adNetwork },
                        { "ad_format", adFormat },
                        { "ad_unit_name", instanceName },
                        { "placement", placement },
                        { "currency", "USD" },
                        { "value", revenue }
                    });
            });
        }
    }
}
