using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class HomeScreenView : MonoBehaviour
    {
        private const string DefaultLevelTextFormat = "Level {0}";
        private const float BadgePulseScale = 1.15f;
        private const float BadgePulseDuration = 0.55f;

        [SerializeField] private Button _loginPopupButton;
        [SerializeField] private RectTransform _loginBadgeRoot;
        [SerializeField] private Button _starterPackButton;
        [SerializeField] private Button _noAdsButton;
        [SerializeField] private Button _playButton;
        [SerializeField] private RectTransform _playButtonRect;
        [SerializeField] private TMP_Text _playLevelText;
        [SerializeField] private string _levelTextFormat = DefaultLevelTextFormat;

        private int _displayedLevel = -1;
        private bool _isLoginBadgeVisible;
        private Tween _badgePulseTween;

        public RectTransform PlayButtonRect => _playButtonRect;

        public event Action PlayClicked;
        public event Action LoginPopupClicked;
        public event Action StarterPackClicked;
        public event Action NoAdsClicked;

        private void OnEnable()
        {
            WireButtons(subscribe: true);
            if (_isLoginBadgeVisible)
            {
                StartBadgePulse();
            }
        }

        private void OnDisable()
        {
            WireButtons(subscribe: false);
            StopBadgePulse();
        }

        public void SetLevel(int levelNumber)
        {
            int clampedLevel = Mathf.Max(1, levelNumber);
            if (_displayedLevel == clampedLevel)
            {
                return;
            }

            _displayedLevel = clampedLevel;
            if (_playLevelText != null)
            {
                string format = string.IsNullOrEmpty(_levelTextFormat) ? DefaultLevelTextFormat : _levelTextFormat;
                _playLevelText.SetText(format, clampedLevel);
            }
        }

        public void SetLoginBadgeVisible(bool visible)
        {
            _isLoginBadgeVisible = visible;
            if (_loginBadgeRoot == null)
            {
                return;
            }

            _loginBadgeRoot.gameObject.SetActive(visible);
            if (visible && isActiveAndEnabled)
            {
                StartBadgePulse();
            }
            else
            {
                StopBadgePulse();
            }
        }

        public void SetNoAdsVisible(bool visible)
        {
            if (_noAdsButton != null)
            {
                _noAdsButton.gameObject.SetActive(visible);
            }
        }

        public void SetStarterPackVisible(bool visible)
        {
            if (_starterPackButton != null)
            {
                _starterPackButton.gameObject.SetActive(visible);
            }
        }

        private void WireButtons(bool subscribe)
        {
            UILayoutHelpers.WireButton(_playButton, HandlePlayClicked, subscribe);
            UILayoutHelpers.WireButton(_loginPopupButton, HandleLoginPopupClicked, subscribe);
            UILayoutHelpers.WireButton(_starterPackButton, HandleStarterPackClicked, subscribe);
            UILayoutHelpers.WireButton(_noAdsButton, HandleNoAdsClicked, subscribe);
        }

        private void HandlePlayClicked()
        {
            PlayClicked?.Invoke();
        }

        private void HandleLoginPopupClicked()
        {
            LoginPopupClicked?.Invoke();
        }

        private void HandleStarterPackClicked()
        {
            StarterPackClicked?.Invoke();
        }

        private void HandleNoAdsClicked()
        {
            NoAdsClicked?.Invoke();
        }

        private void StartBadgePulse()
        {
            if (_loginBadgeRoot == null || !_loginBadgeRoot.gameObject.activeInHierarchy || _badgePulseTween.isAlive)
            {
                return;
            }

            _loginBadgeRoot.localScale = Vector3.one;
            _badgePulseTween = Tween.Scale(
                _loginBadgeRoot,
                1f,
                BadgePulseScale,
                BadgePulseDuration,
                Ease.InOutSine,
                cycles: -1,
                cycleMode: CycleMode.Yoyo,
                useUnscaledTime: true);
        }

        private void StopBadgePulse()
        {
            _badgePulseTween.Stop();
            if (_loginBadgeRoot != null)
            {
                _loginBadgeRoot.localScale = Vector3.one;
            }
        }
    }
}
