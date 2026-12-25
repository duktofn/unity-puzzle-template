using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class FakeConsentService : IConsentService
    {
        public bool RequiresPrivacyOptions { get; set; }
        public ConsentStatus Status { get; private set; } = ConsentStatus.Unknown;
        public ConsentStatus SimulatedStatus { get; set; } = ConsentStatus.Obtained;

        public UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Status = SimulatedStatus;
            return UniTask.FromResult(Status);
        }

        public UniTask ShowPrivacyOptionsAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Status = SimulatedStatus;
            return UniTask.CompletedTask;
        }
    }
}
