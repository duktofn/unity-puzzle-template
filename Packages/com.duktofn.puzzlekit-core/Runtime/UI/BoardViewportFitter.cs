using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class BoardViewportFitter : MonoBehaviour
    {
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private Rect _normalizedViewport = new Rect(0.05f, 0.12f, 0.9f, 0.72f);
        [SerializeField] private float _padding = 0.25f;

        public Rect NormalizedViewport
        {
            get => _normalizedViewport;
            set => _normalizedViewport = value;
        }

        public float Padding
        {
            get => _padding;
            set => _padding = Mathf.Max(0f, value);
        }

        public void Fit(Bounds boardBounds)
        {
            Camera cam = _targetCamera != null ? _targetCamera : Camera.main;
            if (cam == null)
            {
                return;
            }

            float aspect = cam.aspect;
            Vector2 viewportCenter = _normalizedViewport.center;
            float offsetXNormalized = 0.5f - viewportCenter.x;
            float offsetYNormalized = 0.5f - viewportCenter.y;

            if (cam.orthographic)
            {
                float orthoSize = CalculateOrthoSize(boardBounds, _normalizedViewport, aspect, _padding);
                cam.orthographicSize = orthoSize;

                float visibleHeight = orthoSize * 2f;
                float visibleWidth = visibleHeight * aspect;
                Vector3 camPos = cam.transform.position;
                camPos.x = boardBounds.center.x + offsetXNormalized * visibleWidth;
                camPos.y = boardBounds.center.y + offsetYNormalized * visibleHeight;
                cam.transform.position = camPos;
            }
            else
            {
                float distance = CalculatePerspectiveDistance(boardBounds, _normalizedViewport, cam.fieldOfView, aspect, _padding);
                Transform camTransform = cam.transform;
                float visibleHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                float visibleWidth = visibleHeight * aspect;

                Vector3 centeredPos = boardBounds.center - camTransform.forward * distance;
                Vector3 marginShift = camTransform.right * (offsetXNormalized * visibleWidth) +
                                      camTransform.up * (offsetYNormalized * visibleHeight);
                camTransform.position = centeredPos + marginShift;
            }
        }

        public static float CalculateOrthoSize(Bounds boardBounds, Rect normalizedViewport, float cameraAspect, float padding = 0f)
        {
            float width = Mathf.Max(0.001f, boardBounds.size.x + padding * 2f);
            float height = Mathf.Max(0.001f, boardBounds.size.y + padding * 2f);
            float viewportW = Mathf.Clamp(normalizedViewport.width, 0.01f, 1f);
            float viewportH = Mathf.Clamp(normalizedViewport.height, 0.01f, 1f);
            float safeAspect = Mathf.Max(0.01f, cameraAspect);

            float sizeForHeight = height / (2f * viewportH);
            float sizeForWidth = width / (2f * viewportW * safeAspect);
            return Mathf.Max(sizeForHeight, sizeForWidth);
        }

        public static float CalculatePerspectiveDistance(
            Bounds boardBounds,
            Rect normalizedViewport,
            float verticalFovDegrees,
            float cameraAspect,
            float padding = 0f)
        {
            float width = Mathf.Max(0.001f, boardBounds.size.x + padding * 2f);
            float height = Mathf.Max(0.001f, boardBounds.size.y + padding * 2f);
            float viewportW = Mathf.Clamp(normalizedViewport.width, 0.01f, 1f);
            float viewportH = Mathf.Clamp(normalizedViewport.height, 0.01f, 1f);
            float safeAspect = Mathf.Max(0.01f, cameraAspect);

            float halfVRad = Mathf.Clamp(verticalFovDegrees, 1f, 179f) * 0.5f * Mathf.Deg2Rad;
            float tanHalfV = Mathf.Tan(halfVRad);
            float tanHalfH = tanHalfV * safeAspect;

            float distForHeight = height / (2f * viewportH * tanHalfV);
            float distForWidth = width / (2f * viewportW * tanHalfH);
            return Mathf.Max(distForHeight, distForWidth) + boardBounds.extents.z;
        }
    }
}
