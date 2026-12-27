using System;
using PrimeTween;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class GameplayPausePopupView : MonoBehaviour
    {
        [SerializeField] private GameObject _popupRoot;
        [SerializeField] private CanvasGroup _backdropCanvasGroup;
        [SerializeField] private RectTransform _cardRect;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdropCloseButton;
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
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _homeButton;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private IAudioService _audioService;
        private IHapticService _hapticService;
        private AndroidBackHandler _backHandler;
        private IDisposable _backToken;

        public event Action Resumed;
        public event Action RestartRequested;
        public event Action HomeRequested;

        public bool IsOpen { get; private set; }

        private void OnEnable()
        {
            WireListeners(true);
        }

        private void OnDisable()
        {
            WireListeners(false);
            IsOpen = false;
            ReleaseBackToken();
            StopTweens();

            GameObject root = ResolveRoot();
            if (root != gameObject)
            {
                root.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            IsOpen = false;
            StopTweens();
            Unbind();
        }

        public void Bind(IAudioService audioService, IHapticService hapticService, AndroidBackHandler backHandler = null)
        {
            ReleaseBackToken();
            _audioService = audioService;
            _hapticService = hapticService;
            _backHandler = backHandler;

            if (IsOpen && _backHandler != null)
            {
                _backToken = _backHandler.PushPopup(HandleCloseClicked);
            }

            Refresh();
        }

        public void Unbind()
        {
            ReleaseBackToken();
            _audioService = null;
            _hapticService = null;
            _backHandler = null;
        }

        public void Refresh()
        {
            bool hasAudio = _audioService != null;
            bool soundOn = hasAudio && !_audioService.SfxMuted;
            bool musicOn = hasAudio && !_audioService.MusicMuted;
            bool hasHaptics = _hapticService != null;
            bool hapticsOn = hasHaptics && _hapticService.Enabled;

            ApplyToggleSprite(_soundToggleIcon, soundOn);
            ApplyToggleSprite(_musicToggleIcon, musicOn);
            ApplyToggleSprite(_hapticsToggleIcon, hapticsOn);

            if (_soundToggleButton != null)
            {
                _soundToggleButton.interactable = hasAudio;
            }

            if (_soundSlider != null)
            {
                _soundSlider.interactable = hasAudio;
                _soundSlider.SetValueWithoutNotify(hasAudio ? Mathf.Clamp01(_audioService.SfxVolume) : 0f);
            }

            if (_musicToggleButton != null)
            {
                _musicToggleButton.interactable = hasAudio;
            }

            if (_musicSlider != null)
            {
                _musicSlider.interactable = hasAudio;
                _musicSlider.SetValueWithoutNotify(hasAudio ? Mathf.Clamp01(_audioService.MusicVolume) : 0f);
            }

            if (_hapticsToggleButton != null)
            {
                _hapticsToggleButton.interactable = hasHaptics;
            }
        }

        public void Show()
        {
            if (IsOpen)
            {
                Refresh();
                return;
            }

            IsOpen = true;
            StopTweens();
            Refresh();
            ResolveRoot().SetActive(true);

            if (_backHandler != null)
            {
                _backToken = _backHandler.PushPopup(HandleCloseClicked);
            }

            UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
        }

        public void Hide()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            ReleaseBackToken();
            StopTweens();

            if (_backdropCanvasGroup != null)
            {
                _backdropCanvasGroup.blocksRaycasts = false;
            }

            GameObject root = ResolveRoot();
            if (_gameFeelPreset != null && gameObject.activeInHierarchy && root.activeInHierarchy)
            {
                Tween hideTween = UIGameFeelPlayer.PlayPopupHide(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
                if (hideTween.isAlive)
                {
                    hideTween.OnComplete(this, static popup => popup.CompletePendingHide(), warnIfTargetDestroyed: false);
                    return;
                }
            }

            CompletePendingHide();
        }

        private GameObject ResolveRoot() => _popupRoot != null ? _popupRoot : gameObject;

        private void CompletePendingHide()
        {
            if (IsOpen)
            {
                return;
            }

            ResolveRoot().SetActive(false);
        }

        private void ApplyToggleSprite(Image icon, bool isOn)
        {
            if (icon == null)
            {
                return;
            }

            Sprite target = isOn ? _toggleOnSprite : _toggleOffSprite;
            if (target != null)
            {
                icon.sprite = target;
            }
        }

        private void ReleaseBackToken()
        {
            if (_backToken != null)
            {
                _backToken.Dispose();
                _backToken = null;
            }
        }

        private void StopTweens()
        {
            if (_backdropCanvasGroup != null)
            {
                Tween.StopAll(_backdropCanvasGroup);
            }

            if (_cardRect != null)
            {
                Tween.StopAll(_cardRect);
            }
        }

        private void WireListeners(bool subscribe)
        {
            UILayoutHelpers.WireButton(_closeButton, HandleCloseClicked, subscribe);
            UILayoutHelpers.WireButton(_backdropCloseButton, HandleCloseClicked, subscribe);
            UILayoutHelpers.WireButton(_soundToggleButton, HandleSoundToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_musicToggleButton, HandleMusicToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_hapticsToggleButton, HandleHapticsToggleClicked, subscribe);
            UILayoutHelpers.WireButton(_restartButton, HandleRestartClicked, subscribe);
            UILayoutHelpers.WireButton(_homeButton, HandleHomeClicked, subscribe);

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
        }

        private void HandleSoundToggleClicked()
        {
            if (!IsOpen || _audioService == null)
            {
                return;
            }

            _audioService.SfxMuted = !_audioService.SfxMuted;
            ApplyToggleSprite(_soundToggleIcon, !_audioService.SfxMuted);
        }

        private void HandleSoundSliderChanged(float value)
        {
            if (!IsOpen || _audioService == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(value);
            _audioService.SfxVolume = clamped;
            if (clamped > 0f && _audioService.SfxMuted)
            {
                _audioService.SfxMuted = false;
                ApplyToggleSprite(_soundToggleIcon, true);
            }
        }

        private void HandleMusicToggleClicked()
        {
            if (!IsOpen || _audioService == null)
            {
                return;
            }

            _audioService.MusicMuted = !_audioService.MusicMuted;
            ApplyToggleSprite(_musicToggleIcon, !_audioService.MusicMuted);
        }

        private void HandleMusicSliderChanged(float value)
        {
            if (!IsOpen || _audioService == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(value);
            _audioService.MusicVolume = clamped;
            if (clamped > 0f && _audioService.MusicMuted)
            {
                _audioService.MusicMuted = false;
                ApplyToggleSprite(_musicToggleIcon, true);
            }
        }

        private void HandleHapticsToggleClicked()
        {
            if (!IsOpen || _hapticService == null)
            {
                return;
            }

            _hapticService.Enabled = !_hapticService.Enabled;
            ApplyToggleSprite(_hapticsToggleIcon, _hapticService.Enabled);
        }

        private void HandleCloseClicked()
        {
            if (!IsOpen)
            {
                return;
            }

            Hide();
            Resumed?.Invoke();
        }

        private void HandleRestartClicked()
        {
            if (!IsOpen)
            {
                return;
            }

            Hide();
            RestartRequested?.Invoke();
        }

        private void HandleHomeClicked()
        {
            if (!IsOpen)
            {
                return;
            }

            Hide();
            HomeRequested?.Invoke();
        }
    }
}
