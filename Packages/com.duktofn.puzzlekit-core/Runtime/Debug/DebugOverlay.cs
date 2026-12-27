#if PUZZLEKIT_DEBUG || DEBUG || UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PuzzleKit.Core
{
    public sealed class DebugOverlay : MonoBehaviour
    {
        private const float CornerHoldDurationSeconds = 1.5f;
        private const float CornerSize = 72f;

        private bool _visible;
        private bool _showAnalytics;
        private bool _threeFingerHeld;
        private float _cornerHoldElapsed;
        private float _smoothedDeltaTime = 1f / 60f;
        private string _levelInput = "1";
        private string _boosterIdInput = "hint";
        private string _rewardedPlacementInput = "revive";
        private Vector2 _scrollPosition;

        public ITimeService TimeService { get; set; }
        public AnalyticsService AnalyticsService { get; set; }
        public Action<int> OnJumpToLevel { get; set; }
        public Action OnInstantWin { get; set; }
        public Action OnInstantLose { get; set; }
        public Action<string, long> OnGrantCurrency { get; set; }
        public Action<string, int> OnGrantBooster { get; set; }
        public Action OnWipeSave { get; set; }
        public Action OnForceInterstitial { get; set; }
        public Action<string> OnForceRewarded { get; set; }
        public Action OnResetAdCooldowns { get; set; }

        private void Awake()
        {
            useGUILayout = false;
        }

        private void Update()
        {
            _smoothedDeltaTime += (Time.unscaledDeltaTime - _smoothedDeltaTime) * 0.1f;

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f1Key.wasPressedThisFrame)
            {
                SetVisible(!_visible);
            }

            int activeTouches = 0;
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                var touches = touchscreen.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    if (touches[i].press.isPressed)
                    {
                        activeTouches++;
                    }
                }
            }

            UpdateThreeFingerToggle(activeTouches);

            bool holdingCorner = false;
            Pointer pointer = Pointer.current;
            if (pointer != null && pointer.press.isPressed)
            {
                Vector2 pos = pointer.position.ReadValue();
                holdingCorner = pos.x <= CornerSize && pos.y >= Screen.height - CornerSize;
            }

            UpdateCornerHoldToggle(holdingCorner);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1))
            {
                SetVisible(!_visible);
            }

            UpdateThreeFingerToggle(Input.touchCount);

            bool holdingCorner = Input.GetMouseButton(0) &&
                Input.mousePosition.x <= CornerSize &&
                Input.mousePosition.y >= Screen.height - CornerSize;
            UpdateCornerHoldToggle(holdingCorner);
#endif
        }

        private void OnGUI()
        {
            if (!_visible)
            {
                return;
            }

            float width = Mathf.Min(420f, Screen.width - 20f);
            float height = Mathf.Min(640f, Screen.height - 20f);
            GUILayout.BeginArea(new Rect(10f, 10f, width, height), GUI.skin.box);
            DrawHeader();
            _scrollPosition = GUILayout.BeginScrollView(_scrollPosition);
            DrawLevelControls();
            DrawEconomyControls();
            DrawAdControls();
            DrawTimeControls();
            DrawSaveControls();
            DrawAnalyticsViewer();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            useGUILayout = visible;
        }

        private void UpdateThreeFingerToggle(int activeTouches)
        {
            if (activeTouches == 3)
            {
                if (!_threeFingerHeld)
                {
                    _threeFingerHeld = true;
                    SetVisible(!_visible);
                }
            }
            else
            {
                _threeFingerHeld = false;
            }
        }

        private void UpdateCornerHoldToggle(bool holdingCorner)
        {
            if (holdingCorner)
            {
                _cornerHoldElapsed += Time.unscaledDeltaTime;
                if (_cornerHoldElapsed >= CornerHoldDurationSeconds)
                {
                    _cornerHoldElapsed = 0f;
                    SetVisible(!_visible);
                }
            }
            else
            {
                _cornerHoldElapsed = 0f;
            }
        }

        private void DrawHeader()
        {
            float fps = _smoothedDeltaTime > 0.0001f ? 1f / _smoothedDeltaTime : 0f;
            float gcMb = GC.GetTotalMemory(false) / (1024f * 1024f);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"PuzzleKit Debug | FPS: {fps:F1} | GC: {gcMb:F1} MB");
            if (GUILayout.Button("X", GUILayout.Width(28f)))
            {
                SetVisible(false);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawLevelControls()
        {
            GUILayout.Label("Level");
            GUILayout.BeginHorizontal();
            _levelInput = GUILayout.TextField(_levelInput, GUILayout.Width(60f));
            if (GUILayout.Button("Jump") && int.TryParse(_levelInput, out int level))
            {
                OnJumpToLevel?.Invoke(level);
            }

            if (GUILayout.Button("Win"))
            {
                OnInstantWin?.Invoke();
            }

            if (GUILayout.Button("Lose"))
            {
                OnInstantLose?.Invoke();
            }

            GUILayout.EndHorizontal();
        }

        private void DrawEconomyControls()
        {
            GUILayout.Label("Economy & Boosters");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1000 Coin"))
            {
                OnGrantCurrency?.Invoke("coin", 1000);
            }

            if (GUILayout.Button("+100 Gem"))
            {
                OnGrantCurrency?.Invoke("gem", 100);
            }

            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _boosterIdInput = GUILayout.TextField(_boosterIdInput, GUILayout.Width(120f));
            if (GUILayout.Button("+5 Booster"))
            {
                OnGrantBooster?.Invoke(_boosterIdInput, 5);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawAdControls()
        {
            GUILayout.Label("Ads");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Force Interstitial"))
            {
                OnForceInterstitial?.Invoke();
            }

            if (GUILayout.Button("Reset Cooldowns"))
            {
                OnResetAdCooldowns?.Invoke();
            }

            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _rewardedPlacementInput = GUILayout.TextField(_rewardedPlacementInput, GUILayout.Width(120f));
            if (GUILayout.Button("Force Rewarded"))
            {
                OnForceRewarded?.Invoke(_rewardedPlacementInput);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawTimeControls()
        {
            if (TimeService == null)
            {
                return;
            }

            GUILayout.Label($"Time UTC: {TimeService.UtcNow:yyyy-MM-dd HH:mm:ss} (Offset: {TimeService.DebugOffset.TotalHours:F1}h)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1h"))
            {
                TimeService.DebugOffset += TimeSpan.FromHours(1);
            }

            if (GUILayout.Button("+1d"))
            {
                TimeService.DebugOffset += TimeSpan.FromDays(1);
            }

            if (GUILayout.Button("Reset"))
            {
                TimeService.DebugOffset = TimeSpan.Zero;
            }

            GUILayout.EndHorizontal();
        }

        private void DrawSaveControls()
        {
            GUILayout.Label("Save");
            if (GUILayout.Button("Wipe Save"))
            {
                OnWipeSave?.Invoke();
            }
        }

        private void DrawAnalyticsViewer()
        {
            if (AnalyticsService == null)
            {
                return;
            }

            IReadOnlyList<AnalyticsEventRecord> events = AnalyticsService.RecentEvents;
            if (GUILayout.Button(_showAnalytics ? $"Hide Analytics ({events.Count})" : $"Show Analytics ({events.Count})"))
            {
                _showAnalytics = !_showAnalytics;
            }

            if (!_showAnalytics)
            {
                return;
            }

            for (int i = events.Count - 1; i >= 0; i--)
            {
                AnalyticsEventRecord record = events[i];
                GUILayout.Label($"{record.TimestampUtc:HH:mm:ss} {record.EventName}");
            }
        }
    }
}
#else
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class DebugOverlay : MonoBehaviour
    {
        private void Awake()
        {
            Destroy(this);
        }
    }
}
#endif
