using System;
using PrimeTween;
using PuzzleKit.GameFeel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PuzzleKit.Starter
{
    public sealed class UIButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        private const float DefaultPressScale = 0.92f;
        private const float DefaultPressDuration = 0.08f;
        private const float DefaultReleaseDuration = 0.16f;

        [SerializeField] private UIGameFeelPreset _preset;
        [SerializeField] private AudioClip _clickClip;

        private Selectable _selectable;
        private Vector3 _baseScale = Vector3.one;
        private Tween _scaleTween;
        private bool _isPressed;
        private int _activePointerId = int.MinValue;

        public Action<AudioClip> OnPlayClickSound { get; set; }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            _baseScale = transform.localScale;
        }

        public void Configure(UIGameFeelPreset preset, AudioClip clickClip = null)
        {
            _preset = preset;
            _clickClip = clickClip;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable())
            {
                return;
            }

            if (_isPressed && _activePointerId != eventData.pointerId)
            {
                return;
            }

            _isPressed = true;
            _activePointerId = eventData.pointerId;
            _scaleTween.Stop();

            float scaleFactor = _preset != null ? _preset.ButtonPressScale : DefaultPressScale;
            float duration = _preset != null ? _preset.ButtonPressDuration : DefaultPressDuration;
            _scaleTween = Tween.Scale(transform, _baseScale * scaleFactor, duration, Ease.OutQuad, useUnscaledTime: true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !_isPressed || eventData.pointerId != _activePointerId)
            {
                return;
            }

            _isPressed = false;
            _activePointerId = int.MinValue;
            PlayRelease();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed || eventData.pointerId != _activePointerId)
            {
                return;
            }

            _isPressed = false;
            _activePointerId = int.MinValue;
            PlayRelease();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable())
            {
                return;
            }

            OnPlayClickSound?.Invoke(_clickClip);
        }

        private void OnDisable()
        {
            _scaleTween.Stop();
            transform.localScale = _baseScale;
            _isPressed = false;
            _activePointerId = int.MinValue;
        }

        private bool IsInteractable()
        {
            return _selectable == null || _selectable.IsInteractable();
        }

        private void PlayRelease()
        {
            _scaleTween.Stop();
            float duration = _preset != null ? _preset.ButtonReleaseDuration : DefaultReleaseDuration;
            _scaleTween = Tween.Scale(transform, _baseScale, duration, Ease.OutBack, useUnscaledTime: true);
        }
    }
}
