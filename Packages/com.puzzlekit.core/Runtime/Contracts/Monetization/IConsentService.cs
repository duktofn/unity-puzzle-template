using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IConsentService
    {
        bool RequiresPrivacyOptions { get; }
        ConsentStatus Status { get; }
        UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct);
        UniTask ShowPrivacyOptionsAsync(CancellationToken ct);
    }
}
