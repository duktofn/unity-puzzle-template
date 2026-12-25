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

        private LevelPlayRewardedAd _rewardedAd;
        private LevelPlayInterstitialAd _interstitialAd;
        private LevelPlayBannerAd _bannerAd;
        private UniTaskCompletionSource<bool> _initTcs;
        private UniTaskCompletionSource<AdResult> _rewardedTcs;
        private UniTaskCompletionSource<AdResult> _interstitialTcs;
        private bool _isInitialized;
        private bool _rewardEarned;
        private bool _isLoadingRewarded;
        private bool _isLoadingInterstitial;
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

            LevelPlayPrivacySettings.SetCOPPA(_adsConfig.childDirected);

#if UNITY_EDITOR || DEBUG || PUZZLEKIT_DEBUG
            if (_config.enableTestSuiteInDev)
            {
                LevelPlaySdk.SetMetaData("is_test_suite", "enable");
            }
#endif

            _initTcs = new UniTaskCompletionSource<bool>();
            LevelPlaySdk.OnInitSuccess += HandleInitSuccess;
            LevelPlaySdk.OnInitFailed += HandleInitFailed;
            LevelPlaySdk.Init(_config.ActiveAppKey);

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
            if (!IsRewardedReady(placementId))
            {
                LoadRewarded();
                return AdResult.NotReady;
            }

            if (_rewardedTcs != null)
            {
                return AdResult.Failed;
            }

            _rewardEarned = false;
            _rewardedTcs = new UniTaskCompletionSource<AdResult>();

            using (ct.Register(() => _rewardedTcs?.TrySetResult(AdResult.Canceled)))
            {
                if (string.IsNullOrEmpty(placementId))
                {
                    _rewardedAd.ShowAd();
                }
                else
                {
                    _rewardedAd.ShowAd(placementName: placementId);
                }

                AdResult result = await _rewardedTcs.Task;
                _rewardedTcs = null;
                return result;
            }
        }

        public async UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct)
        {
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

            using (ct.Register(() => _interstitialTcs?.TrySetResult(AdResult.Canceled)))
            {
                if (string.IsNullOrEmpty(trigger))
                {
                    _interstitialAd.ShowAd();
                }
                else
                {
                    _interstitialAd.ShowAd(placementName: trigger);
                }

                AdResult result = await _interstitialTcs.Task;
                _interstitialTcs = null;
                return result;
            }
        }

        public void SetBannerVisible(bool visible)
        {
            _bannerDesiredVisible = visible;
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
            LevelPlaySdk.OnInitSuccess -= HandleInitSuccess;
            LevelPlaySdk.OnInitFailed -= HandleInitFailed;

            if (_rewardedAd != null)
            {
                _rewardedAd.OnAdLoaded -= HandleRewardedLoaded;
                _rewardedAd.OnAdLoadFailed -= HandleRewardedLoadFailed;
                _rewardedAd.OnAdRewarded -= HandleRewardedEarned;
                _rewardedAd.OnAdClosed -= HandleRewardedClosed;
                _rewardedAd.OnAdDisplayFailed -= HandleRewardedDisplayFailed;
                _rewardedAd.OnAdImpressionDataReady -= HandleImpressionDataReady;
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
                _bannerAd.OnAdImpressionDataReady -= HandleImpressionDataReady;
                _bannerAd.DestroyAd();
                _bannerAd = null;
            }

            _initTcs?.TrySetCanceled();
            _rewardedTcs?.TrySetResult(AdResult.Canceled);
            _interstitialTcs?.TrySetResult(AdResult.Canceled);
        }

        private void HandleInitSuccess(LevelPlayConfiguration configuration)
        {
            LevelPlaySdk.OnInitSuccess -= HandleInitSuccess;
            LevelPlaySdk.OnInitFailed -= HandleInitFailed;

            if (_disposed)
            {
                return;
            }

            _isInitialized = true;
            CreateAds();
            _initTcs?.TrySetResult(true);
        }

        private void HandleInitFailed(LevelPlayInitError error)
        {
            LevelPlaySdk.OnInitSuccess -= HandleInitSuccess;
            LevelPlaySdk.OnInitFailed -= HandleInitFailed;
            _initTcs?.TrySetResult(false);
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

            string bannerId = _config.ActiveBannerAdUnitId;
            if (_config.enableBanner && _adsConfig.bannerEnabled && !string.IsNullOrEmpty(bannerId))
            {
                LevelPlayBannerAd.Config bannerConfig = new LevelPlayBannerAd.Config.Builder()
                    .SetSize(LevelPlayAdSize.BANNER)
                    .SetPosition(LevelPlayBannerPosition.BottomCenter)
                    .SetDisplayOnLoad(false)
                    .SetRespectSafeArea(true)
                    .Build();
                _bannerAd = new LevelPlayBannerAd(bannerId, bannerConfig);
                _bannerAd.OnAdLoaded += HandleBannerLoaded;
                _bannerAd.OnAdImpressionDataReady += HandleImpressionDataReady;
                _bannerAd.LoadAd();
            }
        }

        private void LoadRewarded()
        {
            if (_rewardedAd == null || _isLoadingRewarded)
            {
                return;
            }

            _isLoadingRewarded = true;
            _rewardedAd.LoadAd();
        }

        private void LoadInterstitial()
        {
            if (_interstitialAd == null || _isLoadingInterstitial)
            {
                return;
            }

            _isLoadingInterstitial = true;
            _interstitialAd.LoadAd();
        }

        private void HandleRewardedLoaded(LevelPlayAdInfo adInfo)
        {
            _isLoadingRewarded = false;
        }

        private void HandleRewardedLoadFailed(LevelPlayAdError error)
        {
            _isLoadingRewarded = false;
        }

        private void HandleRewardedEarned(LevelPlayAdInfo adInfo, LevelPlayReward reward)
        {
            _rewardEarned = true;
        }

        private void HandleRewardedClosed(LevelPlayAdInfo adInfo)
        {
            AdResult result = _rewardEarned ? AdResult.Completed : AdResult.ClosedEarly;
            _rewardEarned = false;
            _rewardedTcs?.TrySetResult(result);
            LoadRewarded();
        }

        private void HandleRewardedDisplayFailed(LevelPlayAdInfo adInfo, LevelPlayAdError error)
        {
            _rewardEarned = false;
            _rewardedTcs?.TrySetResult(AdResult.Failed);
            LoadRewarded();
        }

        private void HandleInterstitialLoaded(LevelPlayAdInfo adInfo)
        {
            _isLoadingInterstitial = false;
        }

        private void HandleInterstitialLoadFailed(LevelPlayAdError error)
        {
            _isLoadingInterstitial = false;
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
            _bannerLoaded = true;
            if (_bannerDesiredVisible)
            {
                _bannerAd.ShowAd();
                _bannerAd.ResumeAutoRefresh();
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
