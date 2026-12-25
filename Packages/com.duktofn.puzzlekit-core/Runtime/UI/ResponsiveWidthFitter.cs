using UnityEngine;

namespace PuzzleKit.Core
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class ResponsiveWidthFitter : MonoBehaviour
    {
        [SerializeField] private float _maxWidth = 1120f;

        private RectTransform _rectTransform;
        private RectTransform _parentRectTransform;
        private float _lastParentWidth = -1f;
        private float _lastMaxWidth = -1f;

        public float MaxWidth
        {
            get => _maxWidth;
            set
            {
                _maxWidth = Mathf.Max(1f, value);
                ApplyIfDirty(true);
            }
        }

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
            _parentRectTransform = _rectTransform.parent as RectTransform;
        }

        private void OnEnable()
        {
            _parentRectTransform = _rectTransform.parent as RectTransform;
            ApplyIfDirty(true);
        }

        private void OnTransformParentChanged()
        {
            _parentRectTransform = _rectTransform.parent as RectTransform;
            ApplyIfDirty(true);
        }

        private void Update()
        {
            ApplyIfDirty(false);
        }

        private void ApplyIfDirty(bool force)
        {
            if (_parentRectTransform == null)
            {
                return;
            }

            float parentWidth = _parentRectTransform.rect.width;
            if (parentWidth <= 0f)
            {
                return;
            }

            if (!force &&
                Mathf.Approximately(parentWidth, _lastParentWidth) &&
                Mathf.Approximately(_maxWidth, _lastMaxWidth))
            {
                return;
            }

            _lastParentWidth = parentWidth;
            _lastMaxWidth = _maxWidth;

            if (parentWidth > _maxWidth)
            {
                _rectTransform.anchorMin = new Vector2(0.5f, 0f);
                _rectTransform.anchorMax = new Vector2(0.5f, 1f);
                _rectTransform.sizeDelta = new Vector2(_maxWidth, 0f);
                _rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                _rectTransform.anchorMin = Vector2.zero;
                _rectTransform.anchorMax = Vector2.one;
                _rectTransform.offsetMin = Vector2.zero;
                _rectTransform.offsetMax = Vector2.zero;
            }
        }
    }
}
