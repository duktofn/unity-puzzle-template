using System;
using PrimeTween;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class LosePopupView : MonoBehaviour
    {
        [SerializeField] private GameObject _popupRoot;
        [SerializeField] private CanvasGroup _backdropCanvasGroup;
        [SerializeField] private RectTransform _cardRect;
        [SerializeField] private CanvasGroup _reviveGroup;
        [SerializeField] private Button _payContinueButton;
        [SerializeField] private TMP_Text _payCostText;
        [SerializeField] private Button _adContinueButton;
        [SerializeField] private Button _giveUpButton;
        [SerializeField] private CanvasGroup _navigationGroup;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _homeButton;
        [Min(0f)] [SerializeField] private float _phaseFadeDuration = 0.22f;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private bool _isOpen;
        private bool _isRevivePhase;
        private bool _isTransitioningToFinalLose;
        private bool _canAffordPaid;
        private bool _isAdAvailable;
        private bool _isReviveInteractionEnabled = true;
        private bool _listenersBound;
        private int _operationVersion;
        private int _transitionVersion;
        private Tween _phaseOutTween;
        private Tween _phaseInTween;
        private Tween _paidErrorShakeTween;

        public bool IsOpen => _isOpen;
        public bool IsRevivePhase => _isOpen && _isRevivePhase;

        public event Action PaidReviveRequested;
        public event Action AdReviveRequested;
        public event Action ReviveDeclined;
        public event Action RetryClicked;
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

        public void ShowReviveOffer(long paidCost, bool canAffordPaid, bool isAdAvailable)
        {
            _operationVersion++;
            StopActiveTweens();

            long clampedCost = paidCost > 0 ? paidCost : 0;

            _isOpen = true;
            _isRevivePhase = true;
            _isTransitioningToFinalLose = false;
            _canAffordPaid = canAffordPaid;
            _isAdAvailable = isAdAvailable;
            _isReviveInteractionEnabled = true;

            UILayoutHelpers.SetLongText(_payCostText, clampedCost);
            UILayoutHelpers.SetCanvasGroupState(_reviveGroup, true, 1f, true);
            UILayoutHelpers.SetCanvasGroupState(_navigationGroup, false, 0f, false);
            ApplyReviveButtonStates();

            GameObject root = ResolveRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            BindButtons();
            UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
        }

        public void ShowFinalLose()
        {
            if (_isOpen)
            {
                if (!_isRevivePhase)
                {
                    return;
                }

                TransitionToFinalLose();
                return;
            }

            _operationVersion++;
            StopActiveTweens();

            _isOpen = true;
            _isRevivePhase = false;
            _isTransitioningToFinalLose = false;
            _isReviveInteractionEnabled = false;

            UILayoutHelpers.SetCanvasGroupState(_reviveGroup, false, 0f, false);
            UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 1f, true);

            GameObject root = ResolveRoot();
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            BindButtons();
            UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
        }

        public void SetReviveOptionsState(bool canAffordPaid, bool isAdAvailable)
        {
            _canAffordPaid = canAffordPaid;
            _isAdAvailable = isAdAvailable;
            ApplyReviveButtonStates();
        }

        public void SetReviveInteractionEnabled(bool enabled)
        {
            _isReviveInteractionEnabled = enabled;
            ApplyReviveButtonStates();
        }

        public void PlayPaidErrorFeedback()
        {
            if (!_isOpen || !_isRevivePhase || _payContinueButton == null || _gameFeelPreset == null)
            {
                return;
            }

            if (_paidErrorShakeTween.isAlive)
            {
                _paidErrorShakeTween.Complete();
            }

            _paidErrorShakeTween = UIGameFeelPlayer.PlayErrorShake(_payContinueButton.transform, _gameFeelPreset);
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

        private void TransitionToFinalLose()
        {
            CompletePaidErrorShakeIfAlive();

            _isRevivePhase = false;
            _isTransitioningToFinalLose = true;
            _transitionVersion = _operationVersion;
            ApplyReviveButtonStates();

            if (_reviveGroup != null)
            {
                _reviveGroup.interactable = false;
                _reviveGroup.blocksRaycasts = false;
            }

            if (_navigationGroup != null)
            {
                _navigationGroup.interactable = false;
                _navigationGroup.blocksRaycasts = false;
            }

            if (_phaseFadeDuration <= 0f)
            {
                UILayoutHelpers.SetCanvasGroupState(_reviveGroup, false, 0f, false);
                UILayoutHelpers.SetCanvasGroupState(_navigationGroup, true, 1f, true);
                _isTransitioningToFinalLose = false;
                return;
            }

            if (_reviveGroup == null)
            {
                StartNavigationFadeIn();
                return;
            }

            _phaseOutTween = Tween.Alpha(_reviveGroup, 0f, _phaseFadeDuration, Ease.InQuad, useUnscaledTime: true);
            if (_phaseOutTween.isAlive)
            {
                _phaseOutTween.OnComplete(this, static view => view.OnReviveFadeOutCompleted(), warnIfTargetDestroyed: false);
            }
            else
            {
                OnReviveFadeOutCompleted();
            }
        }

        private void OnReviveFadeOutCompleted()
        {
            if (!_isOpen || _transitionVersion != _operationVersion)
            {
                return;
            }

            UILayoutHelpers.SetCanvasGroupState(_reviveGroup, false, 0f, false);
            StartNavigationFadeIn();
        }

        private void StartNavigationFadeIn()
        {
            if (_navigationGroup == null)
            {
                _isTransitioningToFinalLose = false;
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
            _isTransitioningToFinalLose = false;
        }

        private void ApplyReviveButtonStates()
        {
            bool canInteract = _isOpen && _isRevivePhase && _isReviveInteractionEnabled;

            if (_payContinueButton != null)
            {
                _payContinueButton.interactable = canInteract && _canAffordPaid;
            }

            if (_adContinueButton != null)
            {
                _adContinueButton.interactable = canInteract && _isAdAvailable;
            }

            if (_giveUpButton != null)
            {
                _giveUpButton.interactable = canInteract;
            }
        }

        private void ResetRuntimeStateAndStopTweens()
        {
            if (!_isOpen && !_phaseOutTween.isAlive && !_phaseInTween.isAlive && !_paidErrorShakeTween.isAlive)
            {
                return;
            }

            _operationVersion++;
            _isOpen = false;
            _isRevivePhase = false;
            _isTransitioningToFinalLose = false;
            _isReviveInteractionEnabled = false;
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

            CompletePaidErrorShakeIfAlive();

            if (_cardRect != null)
            {
                Tween.StopAll(_cardRect);
            }

            if (_backdropCanvasGroup != null)
            {
                Tween.StopAll(_backdropCanvasGroup);
            }
        }

        private void CompletePaidErrorShakeIfAlive()
        {
            if (!_paidErrorShakeTween.isAlive)
            {
                return;
            }

            if (_payContinueButton != null)
            {
                _paidErrorShakeTween.Complete();
            }
            else
            {
                _paidErrorShakeTween.Stop();
            }
        }

        private void BindButtons()
        {
            if (_listenersBound)
            {
                return;
            }

            _listenersBound = true;
            UILayoutHelpers.WireButton(_payContinueButton, HandlePayContinueClicked, true);
            UILayoutHelpers.WireButton(_adContinueButton, HandleAdContinueClicked, true);
            UILayoutHelpers.WireButton(_giveUpButton, HandleGiveUpClicked, true);
            UILayoutHelpers.WireButton(_retryButton, HandleRetryClicked, true);
            UILayoutHelpers.WireButton(_homeButton, HandleHomeClicked, true);
        }

        private void UnbindButtons()
        {
            if (!_listenersBound)
            {
                return;
            }

            _listenersBound = false;
            UILayoutHelpers.WireButton(_payContinueButton, HandlePayContinueClicked, false);
            UILayoutHelpers.WireButton(_adContinueButton, HandleAdContinueClicked, false);
            UILayoutHelpers.WireButton(_giveUpButton, HandleGiveUpClicked, false);
            UILayoutHelpers.WireButton(_retryButton, HandleRetryClicked, false);
            UILayoutHelpers.WireButton(_homeButton, HandleHomeClicked, false);
        }

        private void HandlePayContinueClicked()
        {
            if (!_isOpen || !_isRevivePhase || !_isReviveInteractionEnabled || !_canAffordPaid)
            {
                return;
            }

            PaidReviveRequested?.Invoke();
        }

        private void HandleAdContinueClicked()
        {
            if (!_isOpen || !_isRevivePhase || !_isReviveInteractionEnabled || !_isAdAvailable)
            {
                return;
            }

            AdReviveRequested?.Invoke();
        }

        private void HandleGiveUpClicked()
        {
            if (!_isOpen || !_isRevivePhase || !_isReviveInteractionEnabled)
            {
                return;
            }

            ShowFinalLose();
            ReviveDeclined?.Invoke();
        }

        private void HandleRetryClicked()
        {
            if (!_isOpen || _isRevivePhase || _isTransitioningToFinalLose)
            {
                return;
            }

            RetryClicked?.Invoke();
        }

        private void HandleHomeClicked()
        {
            if (!_isOpen || _isRevivePhase || _isTransitioningToFinalLose)
            {
                return;
            }

            HomeClicked?.Invoke();
        }

        private GameObject ResolveRoot() => _popupRoot != null ? _popupRoot : gameObject;
    }
}
