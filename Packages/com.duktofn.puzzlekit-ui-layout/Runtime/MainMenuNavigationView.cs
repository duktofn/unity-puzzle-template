using System;
using PrimeTween;
using PuzzleKit.GameFeel;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class MainMenuNavigationView : MonoBehaviour
    {
        private const int TabCount = 3;
        private const float FallbackStride = 1080f;

        [Serializable]
        public struct TabSlot
        {
            public Button Button;
            public RectTransform Root;
            public RectTransform IconRect;
            public GameObject ActiveIndicator;
        }

        [SerializeField] private TabSlot _shopTab;
        [SerializeField] private TabSlot _homeTab;
        [SerializeField] private TabSlot _settingsTab;
        [SerializeField] private RectTransform _shopPanelRoot;
        [SerializeField] private RectTransform _homePanelRoot;
        [SerializeField] private RectTransform _settingsPanelRoot;
        [SerializeField] private float _slideDuration = 0.28f;
        [SerializeField] private float _activeScale = 1.12f;
        [SerializeField] private float _inactiveScale = 1f;
        [SerializeField] private float _activeIconLift = 12f;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private readonly Tween[] _panelTweens = new Tween[TabCount];
        private readonly Tween[] _scaleTweens = new Tween[TabCount];
        private readonly Tween[] _iconTweens = new Tween[TabCount];
        private readonly float[] _baseIconY = new float[TabCount];

        private MainMenuTab _activeTab = MainMenuTab.Home;
        private float _lastStride;
        private bool _isInitialized;

        public MainMenuTab ActiveTab => _activeTab;
        public event Action<MainMenuTab> TabChanged;

        private void Awake()
        {
            EnsureInitialized();
            _lastStride = ResolvePanelStride();
            ApplyPanelPositions(_lastStride, animate: false);
            ApplyTabVisuals(animate: false);
        }

        private void Start()
        {
            SyncPanelStrideIfChanged();
        }

        private void OnEnable()
        {
            WireButtons(subscribe: true);
            if (_isInitialized)
            {
                SyncPanelStrideIfChanged();
            }
        }

        private void OnDisable()
        {
            WireButtons(subscribe: false);

            bool hadActiveTweens = StopAllTweens();
            if (hadActiveTweens && _isInitialized)
            {
                ApplyPanelPositions(ResolvePanelStride(), animate: false);
                ApplyTabVisuals(animate: false);
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_isInitialized || !isActiveAndEnabled)
            {
                return;
            }

            SyncPanelStrideIfChanged();
        }

        public void SelectTab(MainMenuTab tab, bool animate = true)
        {
            int targetIndex = (int)tab;
            if (targetIndex < 0 || targetIndex >= TabCount)
            {
                return;
            }

            bool changed = tab != _activeTab;
            if (!changed && _isInitialized && animate)
            {
                return;
            }

            EnsureInitialized();
            _activeTab = tab;
            _lastStride = ResolvePanelStride();

            bool shouldAnimate = animate && isActiveAndEnabled;
            ApplyPanelPositions(_lastStride, shouldAnimate);
            ApplyTabVisuals(shouldAnimate);

            if (changed)
            {
                TabChanged?.Invoke(tab);
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            for (int i = 0; i < TabCount; i++)
            {
                TabSlot slot = GetSlot(i);
                if (slot.IconRect != null)
                {
                    _baseIconY[i] = slot.IconRect.anchoredPosition.y;
                }
            }

            _isInitialized = true;
        }

        private void WireButtons(bool subscribe)
        {
            UILayoutHelpers.WireButton(_shopTab.Button, HandleShopClicked, subscribe);
            UILayoutHelpers.WireButton(_homeTab.Button, HandleHomeClicked, subscribe);
            UILayoutHelpers.WireButton(_settingsTab.Button, HandleSettingsClicked, subscribe);
        }

        private void SyncPanelStrideIfChanged()
        {
            float stride = ResolvePanelStride();
            if (Mathf.Approximately(stride, _lastStride))
            {
                return;
            }

            _lastStride = stride;
            StopPanelTweens();
            ApplyPanelPositions(stride, animate: false);
        }

        private void HandleShopClicked()
        {
            SelectTab(MainMenuTab.Shop, animate: true);
        }

        private void HandleHomeClicked()
        {
            SelectTab(MainMenuTab.Home, animate: true);
        }

        private void HandleSettingsClicked()
        {
            SelectTab(MainMenuTab.Settings, animate: true);
        }

        private void ApplyPanelPositions(float stride, bool animate)
        {
            int activeIndex = (int)_activeTab;
            float duration = Mathf.Max(0f, _slideDuration);

            for (int i = 0; i < TabCount; i++)
            {
                _panelTweens[i].Stop();
                RectTransform panel = GetPanel(i);
                if (panel == null)
                {
                    continue;
                }

                float targetX = (i - activeIndex) * stride;
                if (animate && duration > 0f)
                {
                    _panelTweens[i] = Tween.UIAnchoredPositionX(panel, targetX, duration, Ease.OutCubic, useUnscaledTime: true);
                }
                else
                {
                    Vector2 anchoredPosition = panel.anchoredPosition;
                    anchoredPosition.x = targetX;
                    panel.anchoredPosition = anchoredPosition;
                }
            }
        }

        private void ApplyTabVisuals(bool animate)
        {
            int activeIndex = (int)_activeTab;
            float springDuration = _gameFeelPreset != null ? _gameFeelPreset.TabSpringDuration : Mathf.Max(0f, _slideDuration);

            for (int i = 0; i < TabCount; i++)
            {
                _scaleTweens[i].Stop();
                _iconTweens[i].Stop();

                TabSlot slot = GetSlot(i);
                bool isActive = i == activeIndex;

                if (slot.ActiveIndicator != null)
                {
                    slot.ActiveIndicator.SetActive(isActive);
                }

                Vector3 targetScale = Vector3.one * (isActive ? _activeScale : _inactiveScale);
                if (slot.Root != null)
                {
                    if (animate && springDuration > 0f)
                    {
                        _scaleTweens[i] = _gameFeelPreset != null
                            ? UIGameFeelPlayer.PlayTabSpring(slot.Root, targetScale, _gameFeelPreset)
                            : Tween.Scale(slot.Root, targetScale, springDuration, Ease.OutBack, useUnscaledTime: true);
                    }
                    else
                    {
                        slot.Root.localScale = targetScale;
                    }
                }

                if (slot.IconRect != null)
                {
                    float targetY = _baseIconY[i] + (isActive ? _activeIconLift : 0f);
                    if (animate && springDuration > 0f)
                    {
                        _iconTweens[i] = Tween.UIAnchoredPositionY(slot.IconRect, targetY, springDuration, Ease.OutBack, useUnscaledTime: true);
                    }
                    else
                    {
                        Vector2 anchoredPosition = slot.IconRect.anchoredPosition;
                        anchoredPosition.y = targetY;
                        slot.IconRect.anchoredPosition = anchoredPosition;
                    }
                }
            }
        }

        private float ResolvePanelStride()
        {
            RectTransform panel = _homePanelRoot != null
                ? _homePanelRoot
                : (_shopPanelRoot != null ? _shopPanelRoot : _settingsPanelRoot);
            if (panel != null && panel.parent is RectTransform panelParent && panelParent.rect.width > 0f)
            {
                return panelParent.rect.width;
            }

            if (transform is RectTransform selfRect && selfRect.rect.width > 0f)
            {
                return selfRect.rect.width;
            }

            Canvas canvas = GetComponentInParent<Canvas>(includeInactive: true);
            if (canvas != null && canvas.rootCanvas != null && canvas.rootCanvas.transform is RectTransform canvasRect && canvasRect.rect.width > 0f)
            {
                return canvasRect.rect.width;
            }

            return Screen.width > 0 ? Screen.width : FallbackStride;
        }

        private TabSlot GetSlot(int index)
        {
            switch (index)
            {
                case 0:
                    return _shopTab;
                case 1:
                    return _homeTab;
                default:
                    return _settingsTab;
            }
        }

        private RectTransform GetPanel(int index)
        {
            switch (index)
            {
                case 0:
                    return _shopPanelRoot;
                case 1:
                    return _homePanelRoot;
                default:
                    return _settingsPanelRoot;
            }
        }

        private void StopPanelTweens()
        {
            for (int i = 0; i < TabCount; i++)
            {
                _panelTweens[i].Stop();
            }
        }

        private bool StopAllTweens()
        {
            bool hadActive = false;
            for (int i = 0; i < TabCount; i++)
            {
                if (_panelTweens[i].isAlive || _scaleTweens[i].isAlive || _iconTweens[i].isAlive)
                {
                    hadActive = true;
                }

                _panelTweens[i].Stop();
                _scaleTweens[i].Stop();
                _iconTweens[i].Stop();
            }

            return hadActive;
        }
    }
}
