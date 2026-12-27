using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class FakeAdService : IAdService
    {
        public bool RewardedReady { get; set; } = true;
        public bool InterstitialReady { get; set; } = true;
        public AdResult SimulatedRewardedResult { get; set; } = AdResult.Completed;
        public AdResult SimulatedInterstitialResult { get; set; } = AdResult.Completed;
        public float SimulatedDelaySeconds { get; set; }
        public bool BannerVisible { get; private set; }

        public FakeAdService()
        {
#if !UNITY_EDITOR && !DEBUG && !PUZZLEKIT_DEBUG && !PUZZLEKIT_ALLOW_FAKE_MONETIZATION
            if (!UnityEngine.Debug.isDebugBuild)
            {
                throw new InvalidOperationException("Fake monetization service cannot be used in Release builds.");
            }
#endif
        }

        public bool IsRewardedReady(string placementId)
        {
            return RewardedReady;
        }

        public bool IsInterstitialReady()
        {
            return InterstitialReady;
        }

        public async UniTask<AdResult> ShowRewardedAsync(string placementId, CancellationToken ct)
        {
            if (!RewardedReady)
            {
                return AdResult.NotReady;
            }

            if (SimulatedDelaySeconds > 0f)
            {
                bool canceled = await UniTask
                    .Delay(TimeSpan.FromSeconds(SimulatedDelaySeconds), ignoreTimeScale: true, cancellationToken: ct)
                    .SuppressCancellationThrow();
                if (canceled)
                {
                    return AdResult.Canceled;
                }
            }

            return SimulatedRewardedResult;
        }

        public async UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct)
        {
            if (!InterstitialReady)
            {
                return AdResult.NotReady;
            }

            if (SimulatedDelaySeconds > 0f)
            {
                bool canceled = await UniTask
                    .Delay(TimeSpan.FromSeconds(SimulatedDelaySeconds), ignoreTimeScale: true, cancellationToken: ct)
                    .SuppressCancellationThrow();
                if (canceled)
                {
                    return AdResult.Canceled;
                }
            }

            return SimulatedInterstitialResult;
        }

        public void SetBannerVisible(bool visible)
        {
            BannerVisible = visible;
        }
    }
}
