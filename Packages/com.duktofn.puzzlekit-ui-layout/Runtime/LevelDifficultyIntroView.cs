using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class LevelDifficultyIntroView : MonoBehaviour
    {
        [Serializable]
        public struct TierVisual
        {
            public GameObject Root;
            public RectTransform RibbonRect;
            public RectTransform CharacterRect;
            public RectTransform TitleRect;
        }

        private struct TierPose
        {
            public Vector2 RibbonPos;
            public Vector2 CharacterPos;
            public Vector2 TitlePos;
        }

        private const float DefaultRibbonSlideDistance = 1200f;
        private const float ElementSlideOffset = 280f;

        [SerializeField] private GameObject _overlayRoot;
        [SerializeField] private CanvasGroup _backdropCanvasGroup;
        [SerializeField] private Button _skipButton;
        [SerializeField] private TierVisual _easyVisual;
        [SerializeField] private TierVisual _hardVisual;
        [SerializeField] private TierVisual _superHardVisual;
        [SerializeField] private float _enterDuration = 0.35f;
        [SerializeField] private float _holdDuration = 1.15f;
        [SerializeField] private float _exitDuration = 0.28f;
        [SerializeField] private float _backdropAlpha = 0.68f;

        private CancellationTokenSource _playCts;
        private CancellationTokenSource _holdSkipCts;
        private int _playVersion;
        private bool _skipRequested;
        private bool _posesCaptured;
        private TierPose _easyPose;
        private TierPose _hardPose;
        private TierPose _superHardPose;

        public bool IsShowing { get; private set; }

        public static LevelDifficultyTier ResolveTier(int difficulty)
        {
            if (difficulty <= 0)
            {
                return LevelDifficultyTier.Normal;
            }

            if (difficulty == 1)
            {
                return LevelDifficultyTier.Easy;
            }

            if (difficulty == 2)
            {
                return LevelDifficultyTier.Hard;
            }

            return LevelDifficultyTier.SuperHard;
        }

        private void OnEnable()
        {
            if (_skipButton != null)
            {
                _skipButton.onClick.AddListener(HandleSkipClicked);
            }
        }

        private void OnDisable()
        {
            if (_skipButton != null)
            {
                _skipButton.onClick.RemoveListener(HandleSkipClicked);
            }

            _playVersion++;
            CancelActivePlay();
            if (IsShowing)
            {
                CleanupVisuals(allowDeactivateSelf: false);
            }
        }

        private void OnDestroy()
        {
            _playVersion++;
            CancelActivePlay();
            StopAllVisualTweens();
            IsShowing = false;
        }

        public async UniTask PlayIntroAsync(LevelDifficultyTier tier, CancellationToken ct)
        {
            if (tier == LevelDifficultyTier.Normal)
            {
                return;
            }

            ct.ThrowIfCancellationRequested();

            if (destroyCancellationToken.IsCancellationRequested)
            {
                return;
            }

            int version = ++_playVersion;
            CancelActivePlay();

            CaptureRestPoses();
            _skipRequested = false;

            using (CancellationTokenSource playCts = CancellationTokenSource.CreateLinkedTokenSource(ct, destroyCancellationToken))
            {
                _playCts = playCts;
                CancellationToken playToken = playCts.Token;

                try
                {
                    IsShowing = true;
                    StopAllVisualTweens();
                    ActivateTierVisual(tier);

                    if (_overlayRoot != null)
                    {
                        _overlayRoot.SetActive(true);
                    }

                    TierVisual visual = GetVisual(tier);
                    TierPose pose = GetPose(tier);
                    bool isRibbonTier = tier != LevelDifficultyTier.Easy;
                    float enterDuration = Mathf.Max(0f, _enterDuration);
                    float exitDuration = Mathf.Max(0f, _exitDuration);

                    PlayEnterTweens(visual, pose, isRibbonTier, enterDuration);
                    if (enterDuration > 0f)
                    {
                        await DelaySecondsAsync(enterDuration, playToken).SuppressCancellationThrow();
                    }

                    if (!playToken.IsCancellationRequested && !_skipRequested && _holdDuration > 0f)
                    {
                        using (CancellationTokenSource holdCts = CancellationTokenSource.CreateLinkedTokenSource(playToken))
                        {
                            _holdSkipCts = holdCts;
                            try
                            {
                                await DelaySecondsAsync(_holdDuration, holdCts.Token).SuppressCancellationThrow();
                            }
                            finally
                            {
                                if (ReferenceEquals(_holdSkipCts, holdCts))
                                {
                                    _holdSkipCts = null;
                                }
                            }
                        }
                    }

                    if (!playToken.IsCancellationRequested)
                    {
                        StopAllVisualTweens();
                        PlayExitTweens(visual, pose, isRibbonTier, exitDuration);
                        if (exitDuration > 0f)
                        {
                            await DelaySecondsAsync(exitDuration, playToken).SuppressCancellationThrow();
                        }
                    }
                }
                finally
                {
                    if (ReferenceEquals(_playCts, playCts))
                    {
                        _playCts = null;
                    }

                    if (version == _playVersion)
                    {
                        CleanupVisuals(allowDeactivateSelf: true);
                    }
                }
            }

            ct.ThrowIfCancellationRequested();
        }

        private void HandleSkipClicked()
        {
            _skipRequested = true;
            CancellationTokenSource holdCts = _holdSkipCts;
            _holdSkipCts = null;
            if (holdCts != null)
            {
                holdCts.Cancel();
            }
        }

        private void CancelActivePlay()
        {
            _holdSkipCts = null;

            CancellationTokenSource playCts = _playCts;
            _playCts = null;
            if (playCts != null)
            {
                playCts.Cancel();
            }
        }

        private void CaptureRestPoses()
        {
            if (_posesCaptured)
            {
                return;
            }

            _posesCaptured = true;
            _easyPose = CapturePose(_easyVisual);
            _hardPose = CapturePose(_hardVisual);
            _superHardPose = CapturePose(_superHardVisual);
        }

        private static TierPose CapturePose(TierVisual visual)
        {
            return new TierPose
            {
                RibbonPos = visual.RibbonRect != null ? visual.RibbonRect.anchoredPosition : Vector2.zero,
                CharacterPos = visual.CharacterRect != null ? visual.CharacterRect.anchoredPosition : Vector2.zero,
                TitlePos = visual.TitleRect != null ? visual.TitleRect.anchoredPosition : Vector2.zero
            };
        }

        private void ActivateTierVisual(LevelDifficultyTier tier)
        {
            SetActiveSafe(_easyVisual.Root, tier == LevelDifficultyTier.Easy);
            SetActiveSafe(_hardVisual.Root, tier == LevelDifficultyTier.Hard);
            SetActiveSafe(_superHardVisual.Root, tier == LevelDifficultyTier.SuperHard);
        }

        private TierVisual GetVisual(LevelDifficultyTier tier)
        {
            if (tier == LevelDifficultyTier.Easy)
            {
                return _easyVisual;
            }

            if (tier == LevelDifficultyTier.Hard)
            {
                return _hardVisual;
            }

            return _superHardVisual;
        }

        private TierPose GetPose(LevelDifficultyTier tier)
        {
            if (tier == LevelDifficultyTier.Easy)
            {
                return _easyPose;
            }

            if (tier == LevelDifficultyTier.Hard)
            {
                return _hardPose;
            }

            return _superHardPose;
        }

        private void PlayEnterTweens(TierVisual visual, TierPose pose, bool isRibbonTier, float duration)
        {
            if (_backdropCanvasGroup != null)
            {
                if (duration > 0f)
                {
                    _backdropCanvasGroup.alpha = 0f;
                    _ = Tween.Alpha(_backdropCanvasGroup, _backdropAlpha, duration, Ease.OutQuad, useUnscaledTime: true);
                }
                else
                {
                    _backdropCanvasGroup.alpha = _backdropAlpha;
                }
            }

            if (!isRibbonTier)
            {
                AnimatePopIn(visual.RibbonRect, pose.RibbonPos, duration, 0f);
                AnimatePopIn(visual.CharacterRect, pose.CharacterPos, duration, 0f);
                AnimatePopIn(visual.TitleRect, pose.TitlePos, duration * 0.85f, duration * 0.15f);
                return;
            }

            float slideDistance = GetRibbonSlideDistance(visual.RibbonRect);

            if (visual.RibbonRect != null)
            {
                visual.RibbonRect.localScale = Vector3.one;
                if (duration > 0f)
                {
                    visual.RibbonRect.anchoredPosition = pose.RibbonPos + new Vector2(-slideDistance, 0f);
                    _ = Tween.UIAnchoredPosition(visual.RibbonRect, pose.RibbonPos, duration, Ease.OutCubic, useUnscaledTime: true);
                }
                else
                {
                    visual.RibbonRect.anchoredPosition = pose.RibbonPos;
                }
            }

            AnimateSlidePopIn(visual.CharacterRect, pose.CharacterPos, -ElementSlideOffset, duration);
            AnimateSlidePopIn(visual.TitleRect, pose.TitlePos, ElementSlideOffset, duration);
        }

        private void PlayExitTweens(TierVisual visual, TierPose pose, bool isRibbonTier, float duration)
        {
            if (_backdropCanvasGroup != null)
            {
                if (duration > 0f)
                {
                    _ = Tween.Alpha(_backdropCanvasGroup, 0f, duration, Ease.InQuad, useUnscaledTime: true);
                }
                else
                {
                    _backdropCanvasGroup.alpha = 0f;
                }
            }

            if (duration <= 0f)
            {
                return;
            }

            if (!isRibbonTier)
            {
                AnimateScaleOut(visual.RibbonRect, Vector3.one * 0.8f, duration);
                AnimateScaleOut(visual.CharacterRect, Vector3.one * 0.8f, duration);
                AnimateScaleOut(visual.TitleRect, Vector3.one * 0.8f, duration);
                return;
            }

            float slideDistance = GetRibbonSlideDistance(visual.RibbonRect);
            if (visual.RibbonRect != null)
            {
                _ = Tween.UIAnchoredPosition(
                    visual.RibbonRect,
                    pose.RibbonPos + new Vector2(slideDistance, 0f),
                    duration,
                    Ease.InCubic,
                    useUnscaledTime: true);
            }

            AnimateScaleOut(visual.CharacterRect, Vector3.zero, duration);
            AnimateScaleOut(visual.TitleRect, Vector3.zero, duration);
        }

        private static void AnimatePopIn(RectTransform rect, Vector2 restPos, float duration, float delay)
        {
            if (rect == null)
            {
                return;
            }

            rect.anchoredPosition = restPos;
            if (duration > 0f)
            {
                rect.localScale = Vector3.one * 0.6f;
                _ = Tween.Scale(rect, Vector3.one, duration, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
            }
            else
            {
                rect.localScale = Vector3.one;
            }
        }

        private static void AnimateSlidePopIn(RectTransform rect, Vector2 restPos, float offsetX, float duration)
        {
            if (rect == null)
            {
                return;
            }

            if (duration > 0f)
            {
                rect.anchoredPosition = restPos + new Vector2(offsetX, 0f);
                rect.localScale = Vector3.one * 0.7f;
                _ = Tween.UIAnchoredPosition(rect, restPos, duration, Ease.OutBack, useUnscaledTime: true);
                _ = Tween.Scale(rect, Vector3.one, duration, Ease.OutBack, useUnscaledTime: true);
            }
            else
            {
                rect.anchoredPosition = restPos;
                rect.localScale = Vector3.one;
            }
        }

        private static void AnimateScaleOut(RectTransform rect, Vector3 targetScale, float duration)
        {
            if (rect == null)
            {
                return;
            }

            _ = Tween.Scale(rect, targetScale, duration, Ease.InBack, useUnscaledTime: true);
        }

        private static float GetRibbonSlideDistance(RectTransform ribbonRect)
        {
            if (ribbonRect != null && ribbonRect.rect.width > 0f)
            {
                return ribbonRect.rect.width;
            }

            return DefaultRibbonSlideDistance;
        }

        private void CleanupVisuals(bool allowDeactivateSelf)
        {
            StopAllVisualTweens();

            if (_posesCaptured)
            {
                RestorePose(_easyVisual, _easyPose);
                RestorePose(_hardVisual, _hardPose);
                RestorePose(_superHardVisual, _superHardPose);
            }

            if (_backdropCanvasGroup != null)
            {
                _backdropCanvasGroup.alpha = 0f;
            }

            SetActiveSafe(_easyVisual.Root, false);
            SetActiveSafe(_hardVisual.Root, false);
            SetActiveSafe(_superHardVisual.Root, false);

            IsShowing = false;

            if (_overlayRoot != null && (allowDeactivateSelf || _overlayRoot != gameObject))
            {
                _overlayRoot.SetActive(false);
            }
        }

        private void StopAllVisualTweens()
        {
            if (_backdropCanvasGroup != null)
            {
                Tween.StopAll(_backdropCanvasGroup);
            }

            StopTierTweens(_easyVisual);
            StopTierTweens(_hardVisual);
            StopTierTweens(_superHardVisual);
        }

        private static void StopTierTweens(TierVisual visual)
        {
            if (visual.RibbonRect != null)
            {
                Tween.StopAll(visual.RibbonRect);
            }

            if (visual.CharacterRect != null)
            {
                Tween.StopAll(visual.CharacterRect);
            }

            if (visual.TitleRect != null)
            {
                Tween.StopAll(visual.TitleRect);
            }
        }

        private static void RestorePose(TierVisual visual, TierPose pose)
        {
            if (visual.RibbonRect != null)
            {
                visual.RibbonRect.anchoredPosition = pose.RibbonPos;
                visual.RibbonRect.localScale = Vector3.one;
            }

            if (visual.CharacterRect != null)
            {
                visual.CharacterRect.anchoredPosition = pose.CharacterPos;
                visual.CharacterRect.localScale = Vector3.one;
            }

            if (visual.TitleRect != null)
            {
                visual.TitleRect.anchoredPosition = pose.TitlePos;
                visual.TitleRect.localScale = Vector3.one;
            }
        }

        private static void SetActiveSafe(GameObject target, bool active)
        {
            if (target != null)
            {
                target.SetActive(active);
            }
        }

        private static UniTask DelaySecondsAsync(float seconds, CancellationToken ct) =>
            UniTask.Delay(Mathf.CeilToInt(seconds * 1000f), ignoreTimeScale: true, cancellationToken: ct);
    }
}
