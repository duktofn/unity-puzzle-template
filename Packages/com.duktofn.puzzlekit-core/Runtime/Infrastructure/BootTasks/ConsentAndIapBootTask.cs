using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class ConsentAndIapBootTask : IBootTask
    {
        public const string RetryKey = "iap_init";

        private readonly IConsentService _consentService;
        private readonly IIapService _iapService;
        private readonly BackgroundRetryRunner _retryRunner;

        public ConsentAndIapBootTask(
            IConsentService consentService,
            IIapService iapService,
            BackgroundRetryRunner retryRunner = null)
        {
            _consentService = consentService;
            _iapService = iapService;
            _retryRunner = retryRunner;
        }

        public BootStage Stage => BootStage.NetworkAndSdk;
        public int Order => 40;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            try
            {
                await _consentService.RequestConsentAsync(ct);
                await _iapService.InitializeAsync(ct);
            }
            finally
            {
                if (_consentService.Status == ConsentStatus.Unknown || !_iapService.IsInitialized)
                {
                    _retryRunner?.RegisterFailed(RetryKey, RetryInitializeIapAsync);
                }
            }
        }

        private async UniTask<bool> RetryInitializeIapAsync(CancellationToken ct)
        {
            if (_consentService.Status == ConsentStatus.Unknown)
            {
                await _consentService.RequestConsentAsync(ct);
            }

            await _iapService.InitializeAsync(ct);
            return _consentService.Status != ConsentStatus.Unknown && _iapService.IsInitialized;
        }
    }
}
