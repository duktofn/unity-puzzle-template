using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class FakeConsentService : IConsentService
    {
        public bool RequiresPrivacyOptions { get; set; }
        public ConsentStatus Status { get; private set; } = ConsentStatus.Unknown;
        public ConsentStatus SimulatedStatus { get; set; } = ConsentStatus.Obtained;

        public FakeConsentService()
        {
#if !UNITY_EDITOR && !DEBUG && !PUZZLEKIT_DEBUG && !PUZZLEKIT_ALLOW_FAKE_MONETIZATION
            if (!UnityEngine.Debug.isDebugBuild)
            {
                throw new System.InvalidOperationException("Fake monetization service cannot be used in Release builds.");
            }
#endif
        }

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
