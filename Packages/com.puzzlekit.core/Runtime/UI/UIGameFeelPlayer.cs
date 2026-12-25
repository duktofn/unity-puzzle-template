using System;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.Core
{
    public static class UIGameFeelPlayer
    {
        public static Tween PlayButtonPress(Transform target, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.ButtonPressDuration;
            return Tween.Scale(target, preset.ButtonPressScale, duration, Ease.OutQuad, useUnscaledTime: true);
        }

        public static Tween PlayButtonRelease(Transform target, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.ButtonReleaseDuration;
            return Tween.Scale(target, Vector3.one, duration, Ease.OutBack, useUnscaledTime: true);
        }

        public static Tween PlayButtonPunch(Transform target, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.ButtonReleaseDuration;
            return Tween.PunchScale(target, Vector3.one * preset.ButtonPunchStrength, duration, useUnscaledTime: true);
        }

        public static Tween PlayPopupShow(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)
        {
            if (backdrop != null)
            {
                backdrop.alpha = 0f;
                Tween.Alpha(backdrop, preset.PopupDimAlpha, preset.PopupDimDuration, Ease.OutQuad, useUnscaledTime: true);
            }

            panel.localScale = Vector3.one * preset.PopupStartScale;
            float duration = durationOverride ?? preset.PopupShowDuration;
            return Tween.Scale(panel, Vector3.one, duration, Ease.OutBack, useUnscaledTime: true);
        }

        public static Tween PlayPopupHide(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)
        {
            if (backdrop != null)
            {
                Tween.Alpha(backdrop, 0f, preset.PopupHideDuration, Ease.InQuad, useUnscaledTime: true);
            }

            float duration = durationOverride ?? preset.PopupHideDuration;
            return Tween.Scale(panel, preset.PopupStartScale, duration, Ease.InBack, useUnscaledTime: true);
        }

        public static Tween PlayTabSpring(Transform target, Vector3 targetScale, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.TabSpringDuration;
            return Tween.Scale(target, targetScale, duration, Ease.OutBack, useUnscaledTime: true);
        }

        public static Tween PlayCounterRoll(
            long fromValue,
            long toValue,
            UIGameFeelPreset preset,
            Action<long> onValueChanged,
            float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.CounterRollDuration;
            return Tween.Custom(
                0f,
                1f,
                duration,
                t => onValueChanged((long)Mathf.Round(Mathf.Lerp(fromValue, toValue, t))),
                Ease.OutCubic,
                useUnscaledTime: true);
        }

        public static Tween PlayProgressFill(Image fillImage, float targetFill, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.ProgressFillDuration;
            float clampedTarget = Mathf.Clamp01(targetFill);
            return Tween.Custom(
                fillImage,
                fillImage.fillAmount,
                clampedTarget,
                duration,
                (img, value) => img.fillAmount = value,
                Ease.OutCubic,
                useUnscaledTime: true);
        }

        public static Tween PlayErrorShake(Transform target, UIGameFeelPreset preset, float? durationOverride = null)
        {
            float duration = durationOverride ?? preset.ErrorShakeDuration;
            return Tween.ShakeLocalPosition(
                target,
                preset.ErrorShakeStrength,
                duration,
                preset.ErrorShakeFrequency,
                useUnscaledTime: true);
        }
    }
}
