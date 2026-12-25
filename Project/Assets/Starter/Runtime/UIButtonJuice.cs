using System;
using PrimeTween;
using PuzzleKit.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PuzzleKit.Starter
{
    public sealed class UIButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private const float DefaultPressScale = 0.92f;
        private const float DefaultPressDuration = 0.08f;
        private const float DefaultReleaseDuration = 0.16f;

        [SerializeField] private UIGameFeelPreset _preset;
        [SerializeField] private AudioClip _clickClip;

        private Tween _scaleTween;
        private bool _isPressed;

        public Action<AudioClip> OnPlayClickSound { get; set; }

        public void Configure(UIGameFeelPreset preset, AudioClip clickClip = null)
        {
            _preset = preset;
            _clickClip = clickClip;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            _scaleTween.Stop();
            _scaleTween = _preset != null
                ? UIGameFeelPlayer.PlayButtonPress(transform, _preset)
                : Tween.Scale(transform, DefaultPressScale, DefaultPressDuration, Ease.OutQuad, useUnscaledTime: true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed)
            {
                return;
            }

            _isPressed = false;
            PlayRelease();
            OnPlayClickSound?.Invoke(_clickClip);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed)
            {
                return;
            }

            _isPressed = false;
            PlayRelease();
        }

        private void OnDisable()
        {
            _scaleTween.Stop();
            transform.localScale = Vector3.one;
            _isPressed = false;
        }

        private void PlayRelease()
        {
            _scaleTween.Stop();
            _scaleTween = _preset != null
                ? UIGameFeelPlayer.PlayButtonRelease(transform, _preset)
                : Tween.Scale(transform, Vector3.one, DefaultReleaseDuration, Ease.OutBack, useUnscaledTime: true);
        }
    }
}
