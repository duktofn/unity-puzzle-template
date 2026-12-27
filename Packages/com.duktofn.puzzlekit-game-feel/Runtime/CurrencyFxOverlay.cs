using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PrimeTween;
using UnityEngine;

[assembly: InternalsVisibleTo("PuzzleKit.GameFeel.Tests.PlayMode")]

namespace PuzzleKit.GameFeel
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class CurrencyFxOverlay
    {
        private const string OverlayName = "[PuzzleKit_CurrencyFx_OverlayCanvas]";

        private static Canvas _overlayCanvas;
        private static RectTransform _overlayContainer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _overlayCanvas = null;
            _overlayContainer = null;
        }

        public static RectTransform GetOrCreateOverlayContainer(int sortingOrder = 32767)
        {
            if (_overlayContainer != null && _overlayCanvas != null)
            {
                _overlayCanvas.overrideSorting = true;
                _overlayCanvas.sortingOrder = Mathf.Max(_overlayCanvas.sortingOrder, sortingOrder);
                return _overlayContainer;
            }

            GameObject existing = GameObject.Find(OverlayName);
            if (existing != null)
            {
                _overlayCanvas = existing.GetComponent<Canvas>();
                _overlayContainer = existing.GetComponent<RectTransform>();
                if (_overlayCanvas != null && _overlayContainer != null)
                {
                    _overlayCanvas.overrideSorting = true;
                    _overlayCanvas.sortingOrder = Mathf.Max(_overlayCanvas.sortingOrder, sortingOrder);
                    return _overlayContainer;
                }
            }

            UnityEngine.UI.CanvasScaler sceneScaler = FindScreenSpaceCanvasScaler();

            GameObject go = new GameObject(OverlayName);
            if (Application.isPlaying)
            {
                Object.DontDestroyOnLoad(go);
            }

            _overlayCanvas = go.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.overrideSorting = true;
            _overlayCanvas.sortingOrder = sortingOrder;

            UnityEngine.UI.CanvasScaler scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            if (sceneScaler != null)
            {
                scaler.uiScaleMode = sceneScaler.uiScaleMode;
                scaler.scaleFactor = sceneScaler.scaleFactor;
                scaler.referenceResolution = sceneScaler.referenceResolution;
                scaler.screenMatchMode = sceneScaler.screenMatchMode;
                scaler.matchWidthOrHeight = sceneScaler.matchWidthOrHeight;
                scaler.physicalUnit = sceneScaler.physicalUnit;
                scaler.fallbackScreenDPI = sceneScaler.fallbackScreenDPI;
                scaler.defaultSpriteDPI = sceneScaler.defaultSpriteDPI;
                scaler.referencePixelsPerUnit = sceneScaler.referencePixelsPerUnit;
            }
            else
            {
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 2340f);
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
                scaler.referencePixelsPerUnit = 100f;
            }

            _overlayContainer = go.GetComponent<RectTransform>();
            return _overlayContainer;
        }

        public static RectTransform ResolveContainer(Component owner, bool alwaysOnTop, int sortingOrder, RectTransform explicitContainer)
        {
            if (alwaysOnTop)
            {
                return GetOrCreateOverlayContainer(sortingOrder);
            }

            if (explicitContainer != null)
            {
                return explicitContainer;
            }

            Canvas rootCanvas = owner.GetComponentInParent<Canvas>()?.rootCanvas;
            return rootCanvas != null ? rootCanvas.GetComponent<RectTransform>() : owner.GetComponent<RectTransform>();
        }

        public static Vector2 GetEffectiveSize(Vector2 explicitSize, Sprite sprite)
        {
            if (explicitSize.x > 0f && explicitSize.y > 0f)
            {
                return explicitSize;
            }

            if (sprite != null && sprite.rect.width > 0f && sprite.rect.height > 0f)
            {
                return new Vector2(sprite.rect.width, sprite.rect.height);
            }

            return new Vector2(48f, 48f);
        }

        public static Vector2 WorldOrScreenToLocal(
            RectTransform container,
            Vector3 screenOrWorldPos,
            bool isScreenPos,
            Transform sourceTransform = null)
        {
            Vector2 screenPoint;
            if (isScreenPos)
            {
                screenPoint = screenOrWorldPos;
            }
            else
            {
                Canvas srcCanvas = sourceTransform != null ? sourceTransform.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
                Camera sourceCamera;
                if (srcCanvas != null && srcCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    sourceCamera = null;
                }
                else if (srcCanvas != null && srcCanvas.renderMode == RenderMode.ScreenSpaceCamera)
                {
                    sourceCamera = srcCanvas.worldCamera;
                }
                else
                {
                    sourceCamera = srcCanvas != null && srcCanvas.worldCamera != null ? srcCanvas.worldCamera : Camera.main;
                }

                screenPoint = RectTransformUtility.WorldToScreenPoint(sourceCamera, screenOrWorldPos);
            }

            Camera containerCamera = ResolveCanvasCamera(container);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(container, screenPoint, containerCamera, out Vector2 localPoint);
            return localPoint;
        }

        public static RectTransform CreateCoinObject(string name, RectTransform container, Transform fallbackParent, Vector2 size, Sprite sprite, Color tint)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(container != null ? container : fallbackParent, false);
            rect.sizeDelta = size;

            UnityEngine.UI.Image image = go.GetComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.color = tint;
            image.raycastTarget = false;

            go.SetActive(false);
            return rect;
        }

        public static RectTransform RentCoin(Queue<RectTransform> pool, RectTransform container, Transform fallbackParent, string name, Vector2 size, Sprite sprite, Color tint)
        {
            while (pool.Count > 0)
            {
                RectTransform pooled = pool.Dequeue();
                if (pooled == null)
                {
                    continue;
                }

                if (pooled.parent != container)
                {
                    pooled.SetParent(container, false);
                }

                pooled.sizeDelta = size;
                UnityEngine.UI.Image image = pooled.GetComponent<UnityEngine.UI.Image>();
                if (image != null)
                {
                    image.sprite = sprite;
                    image.color = tint;
                }

                pooled.SetAsLastSibling();
                Tween.StopAll(pooled);
                return pooled;
            }

            return CreateCoinObject(name, container, fallbackParent, size, sprite, tint);
        }

        public static void ReleaseCoin(RectTransform coin, HashSet<RectTransform> activeSet, Queue<RectTransform> pool, int maxPoolSize)
        {
            if (ReferenceEquals(coin, null) || !activeSet.Remove(coin) || coin == null)
            {
                return;
            }

            Tween.StopAll(coin);
            coin.localScale = Vector3.one;
            coin.anchoredPosition = Vector2.zero;
            coin.gameObject.SetActive(false);

            if (pool.Count < maxPoolSize)
            {
                pool.Enqueue(coin);
            }
            else
            {
                Object.Destroy(coin.gameObject);
            }
        }

        private static UnityEngine.UI.CanvasScaler FindScreenSpaceCanvasScaler()
        {
            UnityEngine.UI.CanvasScaler[] scalers = Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsInactive.Exclude);
            for (int i = 0; i < scalers.Length; i++)
            {
                UnityEngine.UI.CanvasScaler candidate = scalers[i];
                Canvas candidateCanvas = candidate.GetComponent<Canvas>();
                if (candidateCanvas != null && candidateCanvas.renderMode != RenderMode.WorldSpace)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static Camera ResolveCanvasCamera(Transform target)
        {
            if (target == null)
            {
                return null;
            }

            Canvas rootCanvas = target.GetComponentInParent<Canvas>(true)?.rootCanvas;
            if (rootCanvas == null || rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                return null;
            }

            if (rootCanvas.renderMode == RenderMode.WorldSpace && rootCanvas.worldCamera == null)
            {
                return Camera.main;
            }

            return rootCanvas.worldCamera;
        }
    }
}
