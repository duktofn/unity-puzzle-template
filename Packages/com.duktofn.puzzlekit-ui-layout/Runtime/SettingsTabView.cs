using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class SettingsTabView : MonoBehaviour
    {
        private static readonly char[] LocaleSeparators = { '-', '_' };

        [SerializeField] private Button _soundToggleButton;
        [SerializeField] private Image _soundToggleIcon;
        [SerializeField] private Slider _soundSlider;
        [SerializeField] private Button _musicToggleButton;
        [SerializeField] private Image _musicToggleIcon;
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Button _hapticsToggleButton;
        [SerializeField] private Image _hapticsToggleIcon;
        [SerializeField] private Sprite _toggleOnSprite;
        [SerializeField] private Sprite _toggleOffSprite;

        [SerializeField] private TMP_Dropdown _languageDropdown;
        [SerializeField] private Button _privacyButton;

        private readonly List<string> _localeCodes = new List<string>();
        private IAudioService _audioService;
        private IHapticService _hapticService;
        private ILocalizationService _localizationService;
        private IConsentService _consentService;
        private CancellationTokenSource _privacyCts;
        private bool _uiListenersWired;

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(
            IAudioService audioService,
            IHapticService hapticService,
            ILocalizationService localizationService,
            IConsentService consentService = null)
        {
            Unbind();

            _audioService = audioService;
            _hapticService = hapticService;
            _localizationService = localizationService;
            _consentService = consentService;

            if (_localizationService != null)
            {
                _localizationService.LocaleChanged += HandleLocaleChanged;
            }

            WireUiListeners();
            Refresh();
        }

        public void Unbind()
        {
            CancelPrivacyRequest();

            if (_localizationService != null)
            {
                _localizationService.LocaleChanged -= HandleLocaleChanged;
            }

            UnwireUiListeners();

            _audioService = null;
            _hapticService = null;
            _localizationService = null;
            _consentService = null;
            _localeCodes.Clear();
        }

        public void Refresh()
        {
            RefreshSoundVisuals();
            RefreshMusicVisuals();
            RefreshHapticsVisuals();
            PopulateLanguageDropdown();
            RefreshPrivacyVisibility();
        }

        private void WireUiListeners()
        {
            _uiListenersWired = true;
            SetUiListeners(subscribe: true);
        }

        private void UnwireUiListeners()
        {
            if (!_uiListenersWired)
            {
                return;
            }

            _uiListenersWired = false;
            SetUiListeners(subscribe: false);
        }

        private void SetUiListeners(bool subscribe)
        {
            UILayoutHelpers.WireButton(_soundToggleButton, HandleSoundToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_musicToggleButton, HandleMusicToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_hapticsToggleButton, HandleHapticsToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_privacyButton, HandlePrivacyClicked, subscribe);

            if (_soundSlider != null)
            {
                if (subscribe)
                {
                    _soundSlider.onValueChanged.AddListener(HandleSoundSliderChanged);
                }
                else
                {
                    _soundSlider.onValueChanged.RemoveListener(HandleSoundSliderChanged);
                }
            }

            if (_musicSlider != null)
            {
                if (subscribe)
                {
                    _musicSlider.onValueChanged.AddListener(HandleMusicSliderChanged);
                }
                else
                {
                    _musicSlider.onValueChanged.RemoveListener(HandleMusicSliderChanged);
                }
            }

            if (_languageDropdown != null)
            {
                if (subscribe)
                {
                    _languageDropdown.onValueChanged.AddListener(HandleLanguageDropdownChanged);
                }
                else
                {
                    _languageDropdown.onValueChanged.RemoveListener(HandleLanguageDropdownChanged);
                }
            }
        }

        private void HandleSoundToggleClicked()
        {
            if (_audioService == null)
            {
                return;
            }

            _audioService.SfxMuted = !_audioService.SfxMuted;
            RefreshSoundVisuals();
        }

        private void HandleSoundSliderChanged(float value)
        {
            if (_audioService == null)
            {
                return;
            }

            _audioService.SfxVolume = value;
        }

        private void HandleMusicToggleClicked()
        {
            if (_audioService == null)
            {
                return;
            }

            _audioService.MusicMuted = !_audioService.MusicMuted;
            RefreshMusicVisuals();
        }

        private void HandleMusicSliderChanged(float value)
        {
            if (_audioService == null)
            {
                return;
            }

            _audioService.MusicVolume = value;
        }

        private void HandleHapticsToggleClicked()
        {
            if (_hapticService == null)
            {
                return;
            }

            _hapticService.Enabled = !_hapticService.Enabled;
            RefreshHapticsVisuals();

            if (_hapticService.Enabled)
            {
                _hapticService.Play(HapticType.Light);
            }
        }

        private void HandleLanguageDropdownChanged(int index)
        {
            if (_localizationService == null || index < 0 || index >= _localeCodes.Count)
            {
                return;
            }

            string selectedLocale = _localeCodes[index];
            if (string.Equals(_localizationService.CurrentLocale, selectedLocale, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _localizationService.SetLocale(selectedLocale);
            if (!string.Equals(_localizationService.CurrentLocale, selectedLocale, StringComparison.OrdinalIgnoreCase))
            {
                HandleLocaleChanged();
            }
        }

        private void HandleLocaleChanged()
        {
            if (_languageDropdown == null || _localizationService == null)
            {
                return;
            }

            int matchedIndex = FindLocaleIndex(_localizationService.CurrentLocale);
            if (matchedIndex < 0)
            {
                PopulateLanguageDropdown();
                return;
            }

            _languageDropdown.SetValueWithoutNotify(matchedIndex);
        }

        private void HandlePrivacyClicked()
        {
            if (_consentService == null || _privacyCts != null)
            {
                return;
            }

            ShowPrivacyOptionsAsync().Forget();
        }

        private async UniTaskVoid ShowPrivacyOptionsAsync()
        {
            CancellationTokenSource cts = new CancellationTokenSource();
            _privacyCts = cts;
            IConsentService consentService = _consentService;

            if (_privacyButton != null)
            {
                _privacyButton.interactable = false;
            }

            try
            {
                await consentService.ShowPrivacyOptionsAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (_privacyCts == cts)
                {
                    _privacyCts = null;
                    cts.Dispose();

                    if (_privacyButton != null)
                    {
                        _privacyButton.interactable = true;
                    }

                    RefreshPrivacyVisibility();
                }
            }
        }

        private void CancelPrivacyRequest()
        {
            CancellationTokenSource cts = _privacyCts;
            _privacyCts = null;

            if (_privacyButton != null)
            {
                _privacyButton.interactable = true;
            }

            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
            }
        }

        private void RefreshSoundVisuals()
        {
            bool isSoundOn = _audioService != null && !_audioService.SfxMuted;
            ApplyToggleIcon(_soundToggleIcon, isSoundOn);

            if (_soundSlider != null && _audioService != null)
            {
                _soundSlider.SetValueWithoutNotify(_audioService.SfxVolume);
            }
        }

        private void RefreshMusicVisuals()
        {
            bool isMusicOn = _audioService != null && !_audioService.MusicMuted;
            ApplyToggleIcon(_musicToggleIcon, isMusicOn);

            if (_musicSlider != null && _audioService != null)
            {
                _musicSlider.SetValueWithoutNotify(_audioService.MusicVolume);
            }
        }

        private void RefreshHapticsVisuals()
        {
            bool isHapticsOn = _hapticService != null && _hapticService.Enabled;
            ApplyToggleIcon(_hapticsToggleIcon, isHapticsOn);
        }

        private void PopulateLanguageDropdown()
        {
            if (_languageDropdown == null)
            {
                return;
            }

            _localeCodes.Clear();
            List<TMP_Dropdown.OptionData> options = new List<TMP_Dropdown.OptionData>();

            IReadOnlyList<string> supportedLocales = _localizationService?.SupportedLocales;
            if (supportedLocales != null)
            {
                for (int i = 0; i < supportedLocales.Count; i++)
                {
                    string code = supportedLocales[i];
                    if (string.IsNullOrWhiteSpace(code) || FindLocaleIndex(code) >= 0)
                    {
                        continue;
                    }

                    _localeCodes.Add(code);
                    options.Add(new TMP_Dropdown.OptionData(FormatLocaleLabel(code)));
                }
            }

            _languageDropdown.ClearOptions();
            _languageDropdown.AddOptions(options);
            _languageDropdown.interactable = _localeCodes.Count > 0;

            if (_localeCodes.Count > 0)
            {
                int currentIndex = FindLocaleIndex(_localizationService?.CurrentLocale);
                _languageDropdown.SetValueWithoutNotify(currentIndex >= 0 ? currentIndex : 0);
            }
        }

        private void RefreshPrivacyVisibility()
        {
            if (_privacyButton != null)
            {
                _privacyButton.gameObject.SetActive(_consentService != null && _consentService.RequiresPrivacyOptions);
            }
        }

        private void ApplyToggleIcon(Image icon, bool isOn)
        {
            if (icon == null)
            {
                return;
            }

            Sprite sprite = isOn ? _toggleOnSprite : _toggleOffSprite;
            if (sprite != null)
            {
                icon.sprite = sprite;
            }
        }

        private int FindLocaleIndex(string localeCode)
        {
            if (string.IsNullOrEmpty(localeCode))
            {
                return -1;
            }

            for (int i = 0; i < _localeCodes.Count; i++)
            {
                if (string.Equals(_localeCodes[i], localeCode, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private static string FormatLocaleLabel(string localeCode)
        {
            string trimmed = localeCode.Trim();
            int separatorIndex = trimmed.IndexOfAny(LocaleSeparators);
            string baseCode = (separatorIndex > 0 ? trimmed.Substring(0, separatorIndex) : trimmed).ToLowerInvariant();
            string baseLabel = ResolveBaseLocaleLabel(baseCode);

            if (baseLabel == null)
            {
                return trimmed.ToUpperInvariant();
            }

            if (separatorIndex > 0 && separatorIndex < trimmed.Length - 1)
            {
                string suffix = trimmed.Substring(separatorIndex + 1);
                return $"{baseLabel} ({suffix})";
            }

            return baseLabel;
        }

        private static string ResolveBaseLocaleLabel(string baseCode)
        {
            switch (baseCode)
            {
                case "en":
                    return "English";
                case "vi":
                    return "Vietnamese";
                case "ja":
                    return "Japanese";
                case "ko":
                    return "Korean";
                case "zh":
                    return "Chinese";
                case "es":
                    return "Spanish";
                case "fr":
                    return "French";
                case "de":
                    return "German";
                case "pt":
                    return "Portuguese";
                case "it":
                    return "Italian";
                case "ru":
                    return "Russian";
                case "id":
                    return "Indonesian";
                case "th":
                    return "Thai";
                default:
                    return null;
            }
        }
    }
}
