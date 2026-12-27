using System;
using System.Globalization;
using PrimeTween;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    internal static class UILayoutHelpers
    {
        public static void SetLongText(TMP_Text target, long value)
        {
            if (target == null)
            {
                return;
            }

            Span<char> buffer = stackalloc char[24];
            if (value.TryFormat(buffer, out int charsWritten, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture))
            {
                target.SetText(buffer.Slice(0, charsWritten));
            }
            else
            {
                target.SetText(value.ToString(CultureInfo.InvariantCulture));
            }
        }

        public static void SetCanvasGroupState(CanvasGroup group, bool active, float alpha, bool interactable)
        {
            if (group == null)
            {
                return;
            }

            group.alpha = alpha;
            group.interactable = interactable;
            group.blocksRaycasts = interactable;
            if (group.gameObject.activeSelf != active)
            {
                group.gameObject.SetActive(active);
            }
        }

        public static Tween PlayPopupShowOrSnap(Transform cardRect, CanvasGroup backdrop, UIGameFeelPreset preset)
        {
            if (backdrop != null)
            {
                backdrop.blocksRaycasts = true;
            }

            if (preset == null)
            {
                if (backdrop != null)
                {
                    Tween.StopAll(backdrop);
                    backdrop.alpha = 1f;
                }

                if (cardRect != null)
                {
                    Tween.StopAll(cardRect);
                    cardRect.localScale = Vector3.one;
                }

                return default;
            }

            return UIGameFeelPlayer.PlayPopupShow(cardRect, backdrop, preset);
        }

        public static void WireButton(Button button, UnityAction handler, bool subscribe)
        {
            if (button == null)
            {
                return;
            }

            if (subscribe)
            {
                button.onClick.AddListener(handler);
            }
            else
            {
                button.onClick.RemoveListener(handler);
            }
        }
    }
}
