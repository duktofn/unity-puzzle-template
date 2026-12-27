using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using Unity.Services.LevelPlay;

namespace PuzzleKit.Adapters.LevelPlay
{
    public sealed class LevelPlayConsentService : IConsentService
    {
        private readonly AdsConfig _adsConfig;
        private readonly Func<CancellationToken, UniTask<ConsentStatus>> _consentFlow;
        private readonly Func<CancellationToken, UniTask<ConsentStatus>> _privacyOptionsFlow;
        private readonly Func<CancellationToken, UniTask<bool>> _iosAttRequester;
        private ConsentStatus _status = ConsentStatus.Unknown;

        public bool RequiresPrivacyOptions => _privacyOptionsFlow != null;
        public ConsentStatus Status => _status;

        public LevelPlayConsentService(
            AdsConfig adsConfig,
            Func<CancellationToken, UniTask<ConsentStatus>> consentFlow = null,
            Func<CancellationToken, UniTask<ConsentStatus>> privacyOptionsFlow = null,
            Func<CancellationToken, UniTask<bool>> iosAttRequester = null)
        {
            _adsConfig = adsConfig;
            _consentFlow = consentFlow;
            _privacyOptionsFlow = privacyOptionsFlow;
            _iosAttRequester = iosAttRequester;
        }

        public async UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct)
        {
            LevelPlayPrivacySettings.SetCOPPA(_adsConfig.childDirected);

            if (_adsConfig.childDirected)
            {
                ApplyConsent(ConsentStatus.NotRequired);
                return _status;
            }

            ConsentStatus resolved = _consentFlow != null
                ? await _consentFlow(ct)
                : ConsentStatus.Unknown;

            ApplyConsent(resolved);

#if UNITY_IOS && !UNITY_EDITOR
            if (_iosAttRequester != null)
            {
                await _iosAttRequester(ct);
            }
#endif

            return _status;
        }

        public async UniTask ShowPrivacyOptionsAsync(CancellationToken ct)
        {
            if (_privacyOptionsFlow == null)
            {
                return;
            }

            ConsentStatus updated = await _privacyOptionsFlow(ct);
            ApplyConsent(updated);
        }

        public void ApplyConsent(ConsentStatus status)
        {
            _status = status;
            bool hasConsent = !_adsConfig.childDirected &&
                              (status == ConsentStatus.Obtained || status == ConsentStatus.NotRequired);
            LevelPlayPrivacySettings.SetGDPRConsent(hasConsent);
        }
    }
}
