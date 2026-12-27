using System;
using PrimeTween;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class WinPopupView : MonoBehaviour
    {
        [SerializeField] private GameObject _popupRoot;
        [SerializeField] private CanvasGroup _backdropCanvasGroup;
        [SerializeField] private RectTransform _cardRect;
        [SerializeField] private RectTransform _vfxAnchor;
        [SerializeField] private CanvasGroup _rewardGroup;
        [SerializeField] private Button _adRewardButton;
        [SerializeField] private TMP_Text _adRewardAmountText;
        [SerializeField] private Button _claimRewardButton;
        [SerializeField] private TMP_Text _baseRewardAmountText;
        [SerializeField] private CanvasGroup _navigationGroup;
        [SerializeField] private Button _nextLevelButton;
        [SerializeField] private Button _homeButton;
        [Min(0f)] [SerializeField] private float _phaseFadeDuration = 0.22f;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private bool _isOpen;
        private bool _isNavigationPhase;
        private bool _isTransitioningToNavigation;
        private bool _isAdAvailable;
        private bool _isRewardInteractionEnabled = true;
        private bool _listenersBound;
        private long _adRewardAmount;
        private int _operationVersion;
        private int _transitionVersion;
        private Tween _phaseOutTween;
        private Tween _phaseInTween;

        public bool IsOpen => _isOpen;
        public bool IsNavigationPhase => _isOpen && _isNavigationPhase;
        public RectTransform VfxAnchor => _vfxAnchor;

        public event Action AdRewardRequested;
        public event Action BaseRewardClaimed;
        public event Action NextLevelClicked;
        public event Action HomeClicked;

        private void OnEnable()
        {
            BindButtons();
        }

        private void OnDisable()
        {
            UnbindButtons();
            ResetRuntimeStateAndStopTweens();

            if (_popupRoot != null && _popupRoot != gameObject && _popupRoot.activeSelf)
            {
                _popupRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            UnbindButtons();
            ResetRuntimeStateAndStopTweens();
        }

        public void Show(long baseReward, long adReward, bool isAdAvailable = true)
        {
            _operationVersion++;
            StopActiveTweens();

            long clampedBase = baseReward > 0 ? baseReward : 0;
            long clampedAd = adReward > 0 ? adReward : 0;

            _isOpen = true;
            _isTransitioningToNavigation = false;
            _isRewardInteractionEnabled = true;
            _adRewardAmount = clampedAd;
            _isAdAvailable = isAdAvailable;

            UILayoutHelpers.SetLongText(_baseRewardAmountText, clampedBase);
            UILayoutHelpers.SetLongText(_adRewardAmountText, clampedAd);

            bool hasRewardPhase = clampedBase > 0 || (isAdAvailable && clampedAd > 0);
            if (hasRewardPhase)
            {
                _isNavigationPhase = false;
                UILayoutHelpers.SetCanvasGroupState(_rewardGroup, true, 1f, true);
                UILayoutHelpers.SetCanvasGroupState(_navigationGroup, false, 0f, false);
                ApplyRewardButtonStates();
            }
            else
            {
                _isNavigationPhase = true;
                UILayoutHelpers.SetCanvasGroupState(_rewardGroup, false, 0f, false);
                UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 1f, true);
            }

            GameObject root = ResolveRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            BindButtons();
            UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
        }

        public void SetAdRewardAvailable(bool available)
        {
            _isAdAvailable = available;
            ApplyRewardButtonStates();
        }

        public void SetRewardInteractionEnabled(bool enabled)
        {
            _isRewardInteractionEnabled = enabled;
            ApplyRewardButtonStates();
        }

        public void RevealNavigation()
        {
            if (!_isOpen || _isNavigationPhase)
            {
                return;
            }

            _isNavigationPhase = true;
            _isTransitioningToNavigation = true;
            _transitionVersion = _operationVersion;
            ApplyRewardButtonStates();

            if (_rewardGroup != null)
            {
                _rewardGroup.interactable = false;
                _rewardGroup.blocksRaycasts = false;
            }

            if (_navigationGroup != null)
            {
                _navigationGroup.interactable = false;
                _navigationGroup.blocksRaycasts = false;
            }

            if (_phaseFadeDuration <= 0f)
            {
                UILayoutHelpers.SetCanvasGroupState(_rewardGroup, false, 0f, false);
                UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 1f, true);
                _isTransitioningToNavigation = false;
                return;
            }

            if (_rewardGroup == null)
            {
                StartNavigationFadeIn();
                return;
            }

            _phaseOutTween = Tween.Alpha(_rewardGroup, 0f, _phaseFadeDuration, Ease.InQuad, useUnscaledTime: true);
            if (_phaseOutTween.isAlive)
            {
                _phaseOutTween.OnComplete(this, static view => view.OnRewardFadeOutCompleted(), warnIfTargetDestroyed: false);
            }
            else
            {
                OnRewardFadeOutCompleted();
            }
        }

        public void Hide()
        {
            ResetRuntimeStateAndStopTweens();

            GameObject root = ResolveRoot();
            if (root.activeSelf)
            {
                root.SetActive(false);
            }
        }

        private void OnRewardFadeOutCompleted()
        {
            if (!_isOpen || _transitionVersion != _operationVersion)
            {
                return;
            }

            UILayoutHelpers.SetCanvasGroupState(_rewardGroup, false, 0f, false);
            StartNavigationFadeIn();
        }

        private void StartNavigationFadeIn()
        {
            if (_navigationGroup == null)
            {
                _isTransitioningToNavigation = false;
                return;
            }

            UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 0f, false);

            _phaseInTween = Tween.Alpha(_navigationGroup, 1f, _phaseFadeDuration, Ease.OutQuad, useUnscaledTime: true);
            if (_phaseInTween.isAlive)
            {
                _phaseInTween.OnComplete(this, static view => view.OnNavigationFadeInCompleted(), warnIfTargetDestroyed: false);
            }
            else
            {
                OnNavigationFadeInCompleted();
            }
        }

        private void OnNavigationFadeInCompleted()
        {
            if (!_isOpen || _transitionVersion != _operationVersion)
            {
                return;
            }

            UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 1f, true);
            _isTransitioningToNavigation = false;
        }

        private void ApplyRewardButtonStates()
        {
            bool canInteract = _isOpen && !_isNavigationPhase && _isRewardInteractionEnabled;

            if (_adRewardButton != null)
            {
                bool hasAdOffer = _adRewardAmount > 0;
                if (_adRewardButton.gameObject.activeSelf != hasAdOffer)
                {
                    _adRewardButton.gameObject.SetActive(hasAdOffer);
                }

                _adRewardButton.interactable = canInteract && _isAdAvailable && hasAdOffer;
            }

            if (_claimRewardButton != null)
            {
                _claimRewardButton.interactable = canInteract;
            }
        }

        private void ResetRuntimeStateAndStopTweens()
        {
            if (!_isOpen && !_phaseOutTween.isAlive && !_phaseInTween.isAlive)
            {
                return;
            }

            _operationVersion++;
            _isOpen = false;
            _isNavigationPhase = false;
            _isTransitioningToNavigation = false;
            _isRewardInteractionEnabled = false;
            StopActiveTweens();
        }

        private void StopActiveTweens()
        {
            if (_phaseOutTween.isAlive)
            {
                _phaseOutTween.Stop();
            }

            if (_phaseInTween.isAlive)
            {
                _phaseInTween.Stop();
            }

            if (_cardRect != null)
            {
                Tween.StopAll(_cardRect);
            }

            if (_backdropCanvasGroup != null)
            {
                Tween.StopAll(_backdropCanvasGroup);
            }
        }

        private void BindButtons()
        {
            if (_listenersBound)
            {
                return;
            }

            _listenersBound = true;
            UILayoutHelpers.WireButton(_adRewardButton, HandleAdRewardClicked, true);
            UILayoutHelpers.WireButton(_claimRewardButton, HandleClaimRewardClicked, true);
            UILayoutHelpers.WireButton(_nextLevelButton, HandleNextLevelClicked, true);
            UILayoutHelpers.WireButton(_homeButton, HandleHomeClicked, true);
        }

        private void UnbindButtons()
        {
            if (!_listenersBound)
            {
                return;
            }

            _listenersBound = false;
            UILayoutHelpers.WireButton(_adRewardButton, HandleAdRewardClicked, false);
            UILayoutHelpers.WireButton(_claimRewardButton, HandleClaimRewardClicked, false);
            UILayoutHelpers.WireButton(_nextLevelButton, HandleNextLevelClicked, false);
            UILayoutHelpers.WireButton(_homeButton, HandleHomeClicked, false);
        }

        private void HandleAdRewardClicked()
        {
            if (!_isOpen || _isNavigationPhase || !_isRewardInteractionEnabled || !_isAdAvailable || _adRewardAmount <= 0)
            {
                return;
            }

            AdRewardRequested?.Invoke();
        }

        private void HandleClaimRewardClicked()
        {
            if (!_isOpen || _isNavigationPhase || !_isRewardInteractionEnabled)
            {
                return;
            }

            BaseRewardClaimed?.Invoke();
        }

        private void HandleNextLevelClicked()
        {
            if (!_isOpen || !_isNavigationPhase || _isTransitioningToNavigation)
            {
                return;
            }

            NextLevelClicked?.Invoke();
        }

        private void HandleHomeClicked()
        {
            if (!_isOpen || !_isNavigationPhase || _isTransitioningToNavigation)
            {
                return;
            }

            HomeClicked?.Invoke();
        }

        private GameObject ResolveRoot() => _popupRoot != null ? _popupRoot : gameObject;
    }
}
