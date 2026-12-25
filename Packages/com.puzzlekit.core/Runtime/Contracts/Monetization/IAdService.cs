using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IAdService
    {
        bool IsRewardedReady(string placementId);
        bool IsInterstitialReady();
        UniTask<AdResult> ShowRewardedAsync(string placementId, CancellationToken ct);
        UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct);
        void SetBannerVisible(bool visible);
    }
}
