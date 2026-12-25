using System;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class HapticService : IHapticService
    {
        private readonly ISaveService _saveService;

        public bool Enabled
        {
            get => _saveService.State.settings.hapticsEnabled;
            set
            {
                if (_saveService.State.settings.hapticsEnabled == value)
                {
                    return;
                }

                _saveService.State.settings.hapticsEnabled = value;
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public HapticService(ISaveService saveService)
        {
            _saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
        }

        public void Play(HapticType type)
        {
            if (!Enabled)
            {
                return;
            }

#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }
    }
}
