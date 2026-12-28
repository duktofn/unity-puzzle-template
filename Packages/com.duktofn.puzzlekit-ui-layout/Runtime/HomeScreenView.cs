using System;
using System.Collections.Generic;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class HomeScreenView : MonoBehaviour
    {
        private const string DefaultLevelTextFormat = "Level {0}";
        private const float BadgePulseScale = 1.15f;
        private const float BadgePulseDuration = 0.55f;
        private const float RailScrollOverflowThreshold = 1f;

        [SerializeField] private HomePopupButtonSlot[] _popupButtons;
        [SerializeField] private ScrollRect _leftRailScrollRect;
        [SerializeField] private ScrollRect _rightRailScrollRect;
        [SerializeField] private Button _playButton;
        [SerializeField] private RectTransform _playButtonRect;
        [SerializeField] private TMP_Text _playLevelText;
        [SerializeField] private string _levelTextFormat = DefaultLevelTextFormat;

        private UnityAction[] _popupClickHandlers = Array.Empty<UnityAction>();
        private bool[] _badgeVisible = Array.Empty<bool>();
        private Tween[] _badgePulseTweens = Array.Empty<Tween>();
        private int _displayedLevel = -1;
        private bool _isInitialized;
        private bool _hasStarted;
        private bool _buttonsWired;

        public RectTransform PlayButtonRect => _playButtonRect;
        public IReadOnlyList<HomePopupButtonSlot> PopupButtons => _popupButtons ?? Array.Empty<HomePopupButtonSlot>();

        public event Action PlayClicked;
        public event Action<string> PopupButtonClicked;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            _hasStarted = true;
            RefreshRailScrolling();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            WireButtons(subscribe: true);
            StartVisibleBadgePulses();
            if (_hasStarted)
            {
                RefreshRailScrolling();
            }
        }

        private void OnDisable()
        {
            WireButtons(subscribe: false);
            StopAllBadgePulses();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_isInitialized || !isActiveAndEnabled)
            {
                return;
            }

            RefreshRailScrolling();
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

        public bool SetPopupButtonVisible(string popupId, bool visible)
        {
            EnsureInitialized();
            if (!TryFindSlotIndex(popupId, out int index))
            {
                return false;
            }

            HomePopupButtonSlot slot = _popupButtons[index];
            if (slot.Button == null)
            {
                return false;
            }

            if (slot.Button.gameObject.activeSelf != visible)
            {
                slot.Button.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                StopBadgePulse(index);
            }
            else if (_badgeVisible[index] && isActiveAndEnabled)
            {
                StartBadgePulse(index);
            }

            RefreshRailScrolling();
            return true;
        }

        public bool SetPopupBadgeVisible(string popupId, bool visible)
        {
            EnsureInitialized();
            if (!TryFindSlotIndex(popupId, out int index))
            {
                return false;
            }

            HomePopupButtonSlot slot = _popupButtons[index];
            if (slot.BadgeRoot == null)
            {
                return false;
            }

            _badgeVisible[index] = visible;
            if (slot.BadgeRoot.gameObject.activeSelf != visible)
            {
                slot.BadgeRoot.gameObject.SetActive(visible);
            }

            if (visible && isActiveAndEnabled)
            {
                StartBadgePulse(index);
            }
            else
            {
                StopBadgePulse(index);
            }

            return true;
        }

        public bool IsPopupButtonVisible(string popupId)
        {
            EnsureInitialized();
            return TryFindSlotIndex(popupId, out int index) &&
                   _popupButtons[index].Button != null &&
                   _popupButtons[index].Button.gameObject.activeSelf;
        }

        public bool IsPopupBadgeVisible(string popupId)
        {
            EnsureInitialized();
            return TryFindSlotIndex(popupId, out int index) &&
                   _popupButtons[index].BadgeRoot != null &&
                   _badgeVisible[index];
        }

        public void RefreshRailScrolling()
        {
            RefreshRailScrollRect(_leftRailScrollRect);
            RefreshRailScrollRect(_rightRailScrollRect);
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            int count = _popupButtons != null ? _popupButtons.Length : 0;
            _popupClickHandlers = count > 0 ? new UnityAction[count] : Array.Empty<UnityAction>();
            _badgeVisible = count > 0 ? new bool[count] : Array.Empty<bool>();
            _badgePulseTweens = count > 0 ? new Tween[count] : Array.Empty<Tween>();

            for (int i = 0; i < count; i++)
            {
                HomePopupButtonSlot slot = _popupButtons[i];
                if (slot == null || string.IsNullOrWhiteSpace(slot.PopupId))
                {
                    continue;
                }

                if (HasEarlierSlotWithId(slot.PopupId, i))
                {
                    if (slot.Button != null && !IsSharedGameObject(slot.Button.gameObject, i) && slot.Button.gameObject.activeSelf)
                    {
                        slot.Button.gameObject.SetActive(false);
                    }

                    if (slot.BadgeRoot != null && !IsSharedGameObject(slot.BadgeRoot.gameObject, i) && slot.BadgeRoot.gameObject.activeSelf)
                    {
                        slot.BadgeRoot.gameObject.SetActive(false);
                    }

                    continue;
                }

                string popupId = slot.PopupId;
                _popupClickHandlers[i] = () => HandlePopupButtonClicked(popupId);

                if (slot.Button != null && slot.Button.gameObject.activeSelf != slot.VisibleByDefault)
                {
                    slot.Button.gameObject.SetActive(slot.VisibleByDefault);
                }

                if (slot.BadgeRoot != null && slot.BadgeRoot.gameObject.activeSelf)
                {
                    slot.BadgeRoot.gameObject.SetActive(false);
                }
            }

            _isInitialized = true;
        }

        private bool HasEarlierSlotWithId(string popupId, int beforeIndex)
        {
            for (int j = 0; j < beforeIndex; j++)
            {
                if (_popupClickHandlers[j] != null &&
                    string.Equals(_popupButtons[j].PopupId, popupId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsSharedGameObject(GameObject target, int beforeIndex)
        {
            for (int j = 0; j < beforeIndex; j++)
            {
                if (_popupClickHandlers[j] == null)
                {
                    continue;
                }

                HomePopupButtonSlot other = _popupButtons[j];
                if ((other.Button != null && other.Button.gameObject == target) ||
                    (other.BadgeRoot != null && other.BadgeRoot.gameObject == target))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryFindSlotIndex(string popupId, out int index)
        {
            if (!string.IsNullOrWhiteSpace(popupId) && _popupButtons != null)
            {
                for (int i = 0; i < _popupClickHandlers.Length; i++)
                {
                    if (_popupClickHandlers[i] != null &&
                        string.Equals(_popupButtons[i].PopupId, popupId, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        return true;
                    }
                }
            }

            index = -1;
            return false;
        }

        private void WireButtons(bool subscribe)
        {
            if (_buttonsWired == subscribe)
            {
                return;
            }

            _buttonsWired = subscribe;
            UILayoutHelpers.WireButton(_playButton, HandlePlayClicked, subscribe);

            if (_popupButtons == null)
            {
                return;
            }

            for (int i = 0; i < _popupClickHandlers.Length; i++)
            {
                UnityAction handler = _popupClickHandlers[i];
                if (handler != null)
                {
                    UILayoutHelpers.WireButton(_popupButtons[i].Button, handler, subscribe);
                }
            }
        }

        private void HandlePlayClicked()
        {
            PlayClicked?.Invoke();
        }

        private void HandlePopupButtonClicked(string popupId)
        {
            PopupButtonClicked?.Invoke(popupId);
        }

        private void StartVisibleBadgePulses()
        {
            for (int i = 0; i < _badgeVisible.Length; i++)
            {
                if (_badgeVisible[i])
                {
                    StartBadgePulse(i);
                }
            }
        }

        private void StartBadgePulse(int index)
        {
            RectTransform badgeRoot = _popupButtons[index]?.BadgeRoot;
            if (badgeRoot == null || !badgeRoot.gameObject.activeInHierarchy || _badgePulseTweens[index].isAlive)
            {
                return;
            }

            badgeRoot.localScale = Vector3.one;
            _badgePulseTweens[index] = Tween.Scale(
                badgeRoot,
                1f,
                BadgePulseScale,
                BadgePulseDuration,
                Ease.InOutSine,
                cycles: -1,
                cycleMode: CycleMode.Yoyo,
                useUnscaledTime: true);
        }

        private void StopBadgePulse(int index)
        {
            _badgePulseTweens[index].Stop();
            RectTransform badgeRoot = _popupButtons[index]?.BadgeRoot;
            if (badgeRoot != null)
            {
                badgeRoot.localScale = Vector3.one;
            }
        }

        private void StopAllBadgePulses()
        {
            for (int i = 0; i < _badgePulseTweens.Length; i++)
            {
                StopBadgePulse(i);
            }
        }

        private static void RefreshRailScrollRect(ScrollRect scrollRect)
        {
            if (scrollRect == null)
            {
                return;
            }

            RectTransform content = scrollRect.content;
            RectTransform viewport = scrollRect.viewport != null
                ? scrollRect.viewport
                : scrollRect.transform as RectTransform;
            if (content == null || viewport == null || !content.gameObject.activeInHierarchy)
            {
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(viewport);
            if (viewport.rect.height <= 0f)
            {
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            bool canScroll = content.rect.height > viewport.rect.height + RailScrollOverflowThreshold;
            scrollRect.vertical = canScroll;
            if (!canScroll)
            {
                scrollRect.StopMovement();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }
    }
}
