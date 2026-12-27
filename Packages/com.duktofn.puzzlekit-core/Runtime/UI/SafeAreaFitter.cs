using UnityEngine;

namespace PuzzleKit.Core
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
        }

        private void OnEnable()
        {
            ApplyIfDirty(true);
        }

        private void Update()
        {
            ApplyIfDirty(false);
        }

        private void ApplyIfDirty(bool force)
        {
            int width = Screen.width;
            int height = Screen.height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            ScreenOrientation orientation = Screen.orientation;

            if (!force &&
                safeArea == _lastSafeArea &&
                width == _lastScreenSize.x &&
                height == _lastScreenSize.y &&
                orientation == _lastOrientation)
            {
                return;
            }

            _lastSafeArea = safeArea;
            _lastScreenSize = new Vector2Int(width, height);
            _lastOrientation = orientation;

            Vector2 anchorMin = new Vector2(
                Mathf.Clamp01(safeArea.x / width),
                Mathf.Clamp01(safeArea.y / height));
            Vector2 anchorMax = new Vector2(
                Mathf.Clamp01((safeArea.x + safeArea.width) / width),
                Mathf.Clamp01((safeArea.y + safeArea.height) / height));

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
