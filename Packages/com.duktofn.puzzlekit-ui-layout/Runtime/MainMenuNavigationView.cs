using System;
using System.Collections.Generic;
using PrimeTween;
using PuzzleKit.GameFeel;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class MainMenuNavigationView : MonoBehaviour
    {
        public const string ShopTabId = "shop";
        public const string HomeTabId = "home";
        public const string SettingsTabId = "settings";

        private const float FallbackStride = 1080f;

        [Serializable]
        public sealed class TabEntry
        {
            public string Id;
            public Button Button;
            public RectTransform Root;
            public RectTransform IconRect;
            public GameObject ActiveIndicator;
            public RectTransform PanelRoot;
            public bool VisibleByDefault = true;
        }

        [SerializeField] private TabEntry[] _tabs;
        [SerializeField] private string _defaultTabId = HomeTabId;
        [SerializeField] private float _slideDuration = 0.28f;
        [SerializeField] private float _activeScale = 1.12f;
        [SerializeField] private float _inactiveScale = 1f;
        [SerializeField] private float _activeIconLift = 12f;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private Tween[] _panelTweens = Array.Empty<Tween>();
        private Tween[] _scaleTweens = Array.Empty<Tween>();
        private Tween[] _iconTweens = Array.Empty<Tween>();
        private float[] _baseIconY = Array.Empty<float>();
        private bool[] _visible = Array.Empty<bool>();
        private UnityAction[] _clickHandlers = Array.Empty<UnityAction>();

        private int _activeIndex = -1;
        private string _activeTabId;
        private float _lastStride;
        private int _notifyVersion;
        private bool _isInitialized;

        public string ActiveTabId
        {
            get
            {
                EnsureInitialized();
                return _activeTabId;
            }
        }

        public MainMenuTab ActiveTab => TryToDefaultTab(ActiveTabId, out MainMenuTab tab) ? tab : MainMenuTab.Home;
        public int TabCount => _tabs != null ? _tabs.Length : 0;
        public IReadOnlyList<TabEntry> Tabs => _tabs ?? Array.Empty<TabEntry>();

        public event Action<string> TabIdChanged;
        public event Action<MainMenuTab> TabChanged;

        public static string ToTabId(MainMenuTab tab)
        {
            switch (tab)
            {
                case MainMenuTab.Shop:
                    return ShopTabId;
                case MainMenuTab.Home:
                    return HomeTabId;
                case MainMenuTab.Settings:
                    return SettingsTabId;
                default:
                    return null;
            }
        }

        public static bool TryToDefaultTab(string tabId, out MainMenuTab tab)
        {
            if (string.Equals(tabId, ShopTabId, StringComparison.OrdinalIgnoreCase))
            {
                tab = MainMenuTab.Shop;
                return true;
            }

            if (string.Equals(tabId, HomeTabId, StringComparison.OrdinalIgnoreCase))
            {
                tab = MainMenuTab.Home;
                return true;
            }

            if (string.Equals(tabId, SettingsTabId, StringComparison.OrdinalIgnoreCase))
            {
                tab = MainMenuTab.Settings;
                return true;
            }

            tab = MainMenuTab.Home;
            return false;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            SyncPanelStrideIfChanged();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            WireButtons(subscribe: true);
            SyncPanelStrideIfChanged();
        }

        private void OnDisable()
        {
            WireButtons(subscribe: false);

            if (StopAllTweens())
            {
                _lastStride = ResolvePanelStride();
                ApplyPanelPositions(_lastStride, animate: false);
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

        public bool SelectTab(string tabId, bool animate = true)
        {
            EnsureInitialized();

            int targetIndex = FindTabIndex(tabId);
            if (targetIndex < 0 || !_visible[targetIndex])
            {
                return false;
            }

            bool changed = targetIndex != _activeIndex;
            if (!changed && animate)
            {
                return true;
            }

            _activeIndex = targetIndex;
            _activeTabId = _tabs[targetIndex].Id;
            _lastStride = ResolvePanelStride();

            bool shouldAnimate = animate && isActiveAndEnabled;
            ApplyPanelPositions(_lastStride, shouldAnimate);
            ApplyTabVisuals(shouldAnimate);

            if (changed)
            {
                NotifyTabChanged(_activeTabId);
            }

            return true;
        }

        public bool SelectTab(MainMenuTab tab, bool animate = true)
        {
            return SelectTab(ToTabId(tab), animate);
        }

        public bool SetTabVisible(string tabId, bool visible, bool animate = false)
        {
            EnsureInitialized();

            int index = FindTabIndex(tabId);
            if (index < 0)
            {
                return false;
            }

            if (_visible[index] == visible)
            {
                return true;
            }

            _visible[index] = visible;
            ApplyEntryVisibility(index, visible);

            int previousActiveIndex = _activeIndex;
            if (!visible && index == _activeIndex)
            {
                _activeIndex = ResolveFallbackActiveIndex();
                _activeTabId = _activeIndex >= 0 ? _tabs[_activeIndex].Id : null;
            }
            else if (visible && _activeIndex < 0)
            {
                _activeIndex = index;
                _activeTabId = _tabs[index].Id;
            }

            _lastStride = ResolvePanelStride();
            bool shouldAnimate = animate && isActiveAndEnabled;
            ApplyPanelPositions(_lastStride, shouldAnimate && !visible);
            ApplyTabVisuals(shouldAnimate);

            if (_activeIndex != previousActiveIndex)
            {
                NotifyTabChanged(_activeTabId);
            }

            return true;
        }

        public bool IsTabVisible(string tabId)
        {
            EnsureInitialized();

            int index = FindTabIndex(tabId);
            return index >= 0 && _visible[index];
        }

        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            int count = _tabs != null ? _tabs.Length : 0;
            if (count > 0)
            {
                _panelTweens = new Tween[count];
                _scaleTweens = new Tween[count];
                _iconTweens = new Tween[count];
                _baseIconY = new float[count];
                _visible = new bool[count];
                _clickHandlers = new UnityAction[count];

                bool hasSkippedEntries = false;
                for (int i = 0; i < count; i++)
                {
                    TabEntry entry = _tabs[i];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || FindTabIndex(entry.Id) != i)
                    {
                        hasSkippedEntries = true;
                        continue;
                    }

                    if (entry.IconRect != null)
                    {
                        _baseIconY[i] = entry.IconRect.anchoredPosition.y;
                    }

                    string tabId = entry.Id;
                    _clickHandlers[i] = () => SelectTab(tabId, animate: true);
                    _visible[i] = entry.VisibleByDefault;
                    ApplyEntryVisibility(i, _visible[i]);
                }

                if (hasSkippedEntries)
                {
                    DeactivateSkippedEntries();
                }
            }

            _activeIndex = ResolveFallbackActiveIndex();
            _activeTabId = _activeIndex >= 0 ? _tabs[_activeIndex].Id : null;
            _lastStride = ResolvePanelStride();
            ApplyPanelPositions(_lastStride, animate: false);
            ApplyTabVisuals(animate: false);
            _isInitialized = true;
        }

        private void DeactivateSkippedEntries()
        {
            for (int i = 0; i < _clickHandlers.Length; i++)
            {
                if (_clickHandlers[i] != null)
                {
                    continue;
                }

                TabEntry skipped = _tabs[i];
                if (skipped == null)
                {
                    continue;
                }

                if (skipped.ActiveIndicator != null && skipped.ActiveIndicator.activeSelf && !IsObjectUsedByValidEntry(skipped.ActiveIndicator))
                {
                    skipped.ActiveIndicator.SetActive(false);
                }

                if (skipped.Root != null && skipped.Root.gameObject.activeSelf && !IsObjectUsedByValidEntry(skipped.Root.gameObject))
                {
                    skipped.Root.gameObject.SetActive(false);
                }

                if (skipped.PanelRoot != null && skipped.PanelRoot.gameObject.activeSelf && !IsObjectUsedByValidEntry(skipped.PanelRoot.gameObject))
                {
                    skipped.PanelRoot.gameObject.SetActive(false);
                }
            }
        }

        private bool IsObjectUsedByValidEntry(GameObject target)
        {
            for (int i = 0; i < _clickHandlers.Length; i++)
            {
                if (_clickHandlers[i] == null)
                {
                    continue;
                }

                TabEntry valid = _tabs[i];
                if (valid.ActiveIndicator == target ||
                    (valid.Root != null && valid.Root.gameObject == target) ||
                    (valid.PanelRoot != null && valid.PanelRoot.gameObject == target))
                {
                    return true;
                }
            }

            return false;
        }

        private void WireButtons(bool subscribe)
        {
            for (int i = 0; i < _clickHandlers.Length; i++)
            {
                UnityAction handler = _clickHandlers[i];
                if (handler != null)
                {
                    UILayoutHelpers.WireButton(_tabs[i].Button, handler, subscribe);
                }
            }
        }

        private void SyncPanelStrideIfChanged()
        {
            float stride = ResolvePanelStride();
            if (Mathf.Approximately(stride, _lastStride))
            {
                return;
            }

            _lastStride = stride;
            ApplyPanelPositions(stride, animate: false);
        }

        private void ApplyEntryVisibility(int index, bool visible)
        {
            TabEntry entry = _tabs[index];
            if (!visible)
            {
                if (entry.ActiveIndicator != null)
                {
                    entry.ActiveIndicator.SetActive(false);
                }

                if (entry.Root != null)
                {
                    entry.Root.localScale = Vector3.one * _inactiveScale;
                    if (entry.Root.gameObject.activeSelf)
                    {
                        entry.Root.gameObject.SetActive(false);
                    }
                }

                if (entry.IconRect != null)
                {
                    Vector2 anchoredPosition = entry.IconRect.anchoredPosition;
                    anchoredPosition.y = _baseIconY[index];
                    entry.IconRect.anchoredPosition = anchoredPosition;
                }

                if (entry.PanelRoot != null && entry.PanelRoot.gameObject.activeSelf)
                {
                    entry.PanelRoot.gameObject.SetActive(false);
                }

                return;
            }

            if (entry.Root != null && !entry.Root.gameObject.activeSelf)
            {
                entry.Root.gameObject.SetActive(true);
            }

            if (entry.PanelRoot != null && !entry.PanelRoot.gameObject.activeSelf)
            {
                entry.PanelRoot.gameObject.SetActive(true);
            }
        }

        private void ApplyPanelPositions(float stride, bool animate)
        {
            int activeVisibleOrder = 0;
            if (_activeIndex >= 0)
            {
                for (int i = 0; i < _activeIndex; i++)
                {
                    if (_visible[i])
                    {
                        activeVisibleOrder++;
                    }
                }
            }

            float duration = Mathf.Max(0f, _slideDuration);
            int visibleOrder = 0;

            for (int i = 0; i < _visible.Length; i++)
            {
                _panelTweens[i].Stop();
                if (!_visible[i])
                {
                    continue;
                }

                RectTransform panel = _tabs[i].PanelRoot;
                if (panel != null)
                {
                    float targetX = (visibleOrder - activeVisibleOrder) * stride;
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

                visibleOrder++;
            }
        }

        private void ApplyTabVisuals(bool animate)
        {
            float springDuration = _gameFeelPreset != null ? _gameFeelPreset.TabSpringDuration : Mathf.Max(0f, _slideDuration);

            for (int i = 0; i < _visible.Length; i++)
            {
                _scaleTweens[i].Stop();
                _iconTweens[i].Stop();

                if (!_visible[i])
                {
                    continue;
                }

                TabEntry entry = _tabs[i];
                bool isActive = i == _activeIndex;

                if (entry.ActiveIndicator != null)
                {
                    entry.ActiveIndicator.SetActive(isActive);
                }

                Vector3 targetScale = Vector3.one * (isActive ? _activeScale : _inactiveScale);
                if (entry.Root != null)
                {
                    if (animate && springDuration > 0f)
                    {
                        _scaleTweens[i] = _gameFeelPreset != null
                            ? UIGameFeelPlayer.PlayTabSpring(entry.Root, targetScale, _gameFeelPreset)
                            : Tween.Scale(entry.Root, targetScale, springDuration, Ease.OutBack, useUnscaledTime: true);
                    }
                    else
                    {
                        entry.Root.localScale = targetScale;
                    }
                }

                if (entry.IconRect != null)
                {
                    float targetY = _baseIconY[i] + (isActive ? _activeIconLift : 0f);
                    if (animate && springDuration > 0f)
                    {
                        _iconTweens[i] = Tween.UIAnchoredPositionY(entry.IconRect, targetY, springDuration, Ease.OutBack, useUnscaledTime: true);
                    }
                    else
                    {
                        Vector2 anchoredPosition = entry.IconRect.anchoredPosition;
                        anchoredPosition.y = targetY;
                        entry.IconRect.anchoredPosition = anchoredPosition;
                    }
                }
            }
        }

        private void NotifyTabChanged(string tabId)
        {
            int version = ++_notifyVersion;
            TabIdChanged?.Invoke(tabId);
            if (_notifyVersion == version && TryToDefaultTab(tabId, out MainMenuTab defaultTab))
            {
                TabChanged?.Invoke(defaultTab);
            }
        }

        private int FindTabIndex(string tabId)
        {
            if (string.IsNullOrWhiteSpace(tabId) || _tabs == null)
            {
                return -1;
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                TabEntry entry = _tabs[i];
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Id) && string.Equals(entry.Id, tabId, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private int ResolveFallbackActiveIndex()
        {
            int defaultIndex = FindTabIndex(_defaultTabId);
            if (defaultIndex >= 0 && _visible[defaultIndex])
            {
                return defaultIndex;
            }

            for (int i = 0; i < _visible.Length; i++)
            {
                if (_visible[i])
                {
                    return i;
                }
            }

            return -1;
        }

        private float ResolvePanelStride()
        {
            for (int i = 0; i < _visible.Length; i++)
            {
                if (_visible[i] && TryGetPanelParentWidth(_tabs[i], out float visibleWidth))
                {
                    return visibleWidth;
                }
            }

            for (int i = 0; i < _visible.Length; i++)
            {
                if (TryGetPanelParentWidth(_tabs[i], out float anyWidth))
                {
                    return anyWidth;
                }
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

        private static bool TryGetPanelParentWidth(TabEntry entry, out float width)
        {
            if (entry != null && entry.PanelRoot != null && entry.PanelRoot.parent is RectTransform panelParent && panelParent.rect.width > 0f)
            {
                width = panelParent.rect.width;
                return true;
            }

            width = 0f;
            return false;
        }

        private bool StopAllTweens()
        {
            bool hadActive = false;
            for (int i = 0; i < _panelTweens.Length; i++)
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
