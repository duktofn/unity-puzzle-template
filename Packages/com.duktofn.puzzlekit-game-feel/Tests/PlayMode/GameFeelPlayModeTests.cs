using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PrimeTween;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.GameFeel.Tests.PlayMode
{
    public sealed class GameFeelPlayModeTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [UnityTest]
        public IEnumerator CurrencyFlyAndScatterAnimations_CompleteAndReleasePoolCleanly() => UniTask.ToCoroutine(async () =>
        {
            GameObject canvasGo = new GameObject("FxTestCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(canvasGo);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            GameObject targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(canvasGo.transform, false);
            RectTransform targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.anchoredPosition = new Vector2(200f, 300f);

            GameObject fxGo = new GameObject("FxHost", typeof(RectTransform));
            fxGo.transform.SetParent(canvasGo.transform, false);
            CurrencyFlyAnimation fly = fxGo.AddComponent<CurrencyFlyAnimation>();
            fly.CoinCount = 4;
            fly.DefaultTarget = targetRect;

            int arrived = 0;
            bool allArrived = false;
            fly.OnCoinArrived += () => arrived++;
            fly.OnAllCoinsArrived += () => allArrived = true;

            await fly.PlayAsync(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f), targetRect, isScreenPos: true);

            Assert.AreEqual(4, arrived);
            Assert.IsTrue(allArrived);
            Assert.AreEqual(0, fly.ActiveCoinCount);

            CurrencyScatterAnimation scatter = fxGo.AddComponent<CurrencyScatterAnimation>();
            scatter.CoinCount = 4;

            int disappeared = 0;
            bool allDisappeared = false;
            scatter.OnCoinDisappeared += () => disappeared++;
            scatter.OnAllCoinsDisappeared += () => allDisappeared = true;

            await scatter.PlayAsync(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f), isScreenPos: true);

            Assert.AreEqual(4, disappeared);
            Assert.IsTrue(allDisappeared);
            Assert.AreEqual(0, scatter.ActiveCoinCount);
        });

        [UnityTest]
        public IEnumerator CurrencyFx_OnDestroy_DestroysAllPooledCoinsInOverlayCanvas() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.NextFrame();
            RectTransform overlay = CurrencyFxOverlay.GetOrCreateOverlayContainer();
            int initialChildCount = overlay.childCount;

            GameObject fxGo = new GameObject("FxLeakTestHost", typeof(RectTransform));
            CurrencyFlyAnimation fly = fxGo.AddComponent<CurrencyFlyAnimation>();
            CurrencyScatterAnimation scatter = fxGo.AddComponent<CurrencyScatterAnimation>();
            fly.CoinCount = 5;
            scatter.CoinCount = 4;

            Assert.Greater(overlay.childCount, initialChildCount);

            Object.Destroy(fxGo);
            await UniTask.NextFrame();
            await UniTask.NextFrame();

            Assert.AreEqual(initialChildCount, overlay.childCount);
        });

        [UnityTest]
        public IEnumerator PlayCounterRoll_PreservesPrecisionAboveFloatMaxExactInteger() => UniTask.ToCoroutine(async () =>
        {
            UIGameFeelPreset preset = ScriptableObject.CreateInstance<UIGameFeelPreset>();
            _createdObjects.Add(preset);

            long lastValue = 0;
            Tween tween = UIGameFeelPlayer.PlayCounterRoll(16_777_216L, 16_777_217L, preset, v => lastValue = v, durationOverride: 0.05f);
            await tween;
            Assert.AreEqual(16_777_217L, lastValue);

            GameObject targetGo = new GameObject("CounterTarget");
            _createdObjects.Add(targetGo);
            long lastTargetValue = 0;
            Tween targetTween = UIGameFeelPlayer.PlayCounterRoll(targetGo, 16_777_210L, 16_777_217L, preset, v => lastTargetValue = v, durationOverride: 0.05f);
            await targetTween;
            Assert.AreEqual(16_777_217L, lastTargetValue);

            long shortCircuitValue = 0;
            Tween noOpTween = UIGameFeelPlayer.PlayCounterRoll(16_777_217L, 16_777_217L, preset, v => shortCircuitValue = v);
            Assert.IsFalse(noOpTween.isAlive);
            Assert.AreEqual(16_777_217L, shortCircuitValue);

            long minHighRange = long.MaxValue - 100L;
            long maxHighRange = long.MaxValue;
            List<long> highRangeValues = new List<long>();
            Tween highRangeTween = UIGameFeelPlayer.PlayCounterRoll(
                minHighRange,
                maxHighRange,
                preset,
                v => highRangeValues.Add(v),
                durationOverride: 0.05f);
            await highRangeTween;

            Assert.Greater(highRangeValues.Count, 0);
            for (int i = 0; i < highRangeValues.Count; i++)
            {
                Assert.GreaterOrEqual(highRangeValues[i], minHighRange);
                Assert.LessOrEqual(highRangeValues[i], maxHighRange);
            }

            Assert.AreEqual(maxHighRange, highRangeValues[highRangeValues.Count - 1]);
        });

        [Test]
        public void PlayPopupShowAndHide_WithNullArgs_DoNotThrow()
        {
            UIGameFeelPreset preset = ScriptableObject.CreateInstance<UIGameFeelPreset>();
            _createdObjects.Add(preset);

            GameObject backdropGo = new GameObject("Backdrop", typeof(CanvasGroup));
            _createdObjects.Add(backdropGo);
            CanvasGroup backdrop = backdropGo.GetComponent<CanvasGroup>();

            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupShow(null, null, null));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupHide(null, null, null));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupShow(null, null, preset));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupHide(null, null, preset));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupShow(null, backdrop, preset));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayPopupHide(null, backdrop, preset));
            Assert.DoesNotThrow(() => UIGameFeelPlayer.PlayProgressFill(null, 0.5f, preset));
        }

        [Test]
        public void CurrencyFxOverlay_ReleaseCoin_HandlesDestroyedCoinFakeNullCleanly()
        {
            GameObject coinGo = new GameObject("FakeNullCoin", typeof(RectTransform));
            RectTransform coin = coinGo.GetComponent<RectTransform>();

            HashSet<RectTransform> activeSet = new HashSet<RectTransform> { coin };
            Queue<RectTransform> pool = new Queue<RectTransform>();

            Object.DestroyImmediate(coinGo);

            Assert.IsFalse(ReferenceEquals(coin, null));
            Assert.IsTrue(coin == null);

            Assert.DoesNotThrow(() => CurrencyFxOverlay.ReleaseCoin(coin, activeSet, pool, 32));
            Assert.AreEqual(0, activeSet.Count);
            Assert.AreEqual(0, pool.Count);
        }

        [UnityTest]
        public IEnumerator CurrencyFlyAnimation_MidBurstCancellation_ReleasesAllRentedCoins() => UniTask.ToCoroutine(async () =>
        {
            GameObject canvasGo = new GameObject("CancelFxCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(canvasGo);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            GameObject targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(canvasGo.transform, false);
            RectTransform targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.anchoredPosition = new Vector2(200f, 300f);

            GameObject fxGo = new GameObject("CancelFxHost", typeof(RectTransform));
            fxGo.transform.SetParent(canvasGo.transform, false);
            CurrencyFlyAnimation fly = fxGo.AddComponent<CurrencyFlyAnimation>();
            fly.CoinCount = 6;
            fly.DefaultTarget = targetRect;

            using CancellationTokenSource cts = new CancellationTokenSource();
            UniTask playTask = fly.PlayAsync(
                new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f),
                targetRect,
                isScreenPos: true,
                externalCt: cts.Token);

            Assert.AreEqual(6, fly.ActiveCoinCount);

            cts.Cancel();
            await playTask;
            await UniTask.NextFrame();

            Assert.AreEqual(0, fly.ActiveCoinCount);
        });

        [UnityTest]
        public IEnumerator CurrencyFlyAnimation_DisableReenableImmediateReplay_DoesNotStealReRentedCoins() => UniTask.ToCoroutine(async () =>
        {
            GameObject canvasGo = new GameObject("ReplayFxCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(canvasGo);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            GameObject targetGo = new GameObject("Target", typeof(RectTransform));
            targetGo.transform.SetParent(canvasGo.transform, false);
            RectTransform targetRect = targetGo.GetComponent<RectTransform>();
            targetRect.anchoredPosition = new Vector2(200f, 300f);

            GameObject fxGo = new GameObject("ReplayFxHost", typeof(RectTransform));
            fxGo.transform.SetParent(canvasGo.transform, false);
            CurrencyFlyAnimation fly = fxGo.AddComponent<CurrencyFlyAnimation>();
            fly.CoinCount = 4;
            fly.DefaultTarget = targetRect;

            int arrived = 0;
            bool allArrived = false;
            fly.OnCoinArrived += () => arrived++;
            fly.OnAllCoinsArrived += () => allArrived = true;

            Vector3 startPos = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            UniTask firstPlay = fly.PlayAsync(startPos, targetRect, isScreenPos: true);
            Assert.AreEqual(4, fly.ActiveCoinCount);

            fxGo.SetActive(false);
            fxGo.SetActive(true);

            UniTask secondPlay = fly.PlayAsync(startPos, targetRect, isScreenPos: true);
            await secondPlay;
            await firstPlay;

            Assert.AreEqual(4, arrived);
            Assert.IsTrue(allArrived);
            Assert.AreEqual(0, fly.ActiveCoinCount);
        });

        [Test]
        public void CurrencyFxOverlay_WorldOrScreenToLocal_HandlesInactiveOverlayAndNullCameraScreenSpaceCamera()
        {
            GameObject camGo = new GameObject("MainCamera", typeof(Camera));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            _createdObjects.Add(camGo);

            GameObject containerGo = new GameObject("ContainerCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(containerGo);
            Canvas containerCanvas = containerGo.GetComponent<Canvas>();
            containerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RectTransform container = containerGo.GetComponent<RectTransform>();
            Canvas.ForceUpdateCanvases();

            Vector3 testScreenPos = new Vector3(120f, 240f, 0f);
            Vector2 expectedLocal = CurrencyFxOverlay.WorldOrScreenToLocal(container, testScreenPos, isScreenPos: true);

            GameObject inactiveOverlayCanvasGo = new GameObject("InactiveOverlayCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(inactiveOverlayCanvasGo);
            inactiveOverlayCanvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            GameObject inactiveChildGo = new GameObject("InactiveChild", typeof(RectTransform));
            inactiveChildGo.transform.SetParent(inactiveOverlayCanvasGo.transform, false);
            inactiveChildGo.transform.position = testScreenPos;
            inactiveOverlayCanvasGo.SetActive(false);

            Vector2 inactiveOverlayLocal = CurrencyFxOverlay.WorldOrScreenToLocal(
                container,
                inactiveChildGo.transform.position,
                isScreenPos: false,
                sourceTransform: inactiveChildGo.transform);

            Assert.Less(Vector2.Distance(expectedLocal, inactiveOverlayLocal), 0.01f);

            GameObject screenCameraCanvasGo = new GameObject("ScreenCameraCanvas", typeof(RectTransform), typeof(Canvas));
            _createdObjects.Add(screenCameraCanvasGo);
            Canvas screenCameraCanvas = screenCameraCanvasGo.GetComponent<Canvas>();
            screenCameraCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            screenCameraCanvas.worldCamera = null;
            GameObject screenCameraChildGo = new GameObject("ScreenCameraChild", typeof(RectTransform));
            screenCameraChildGo.transform.SetParent(screenCameraCanvasGo.transform, false);
            screenCameraChildGo.transform.position = testScreenPos;

            Vector2 screenCameraLocal = CurrencyFxOverlay.WorldOrScreenToLocal(
                container,
                screenCameraChildGo.transform.position,
                isScreenPos: false,
                sourceTransform: screenCameraChildGo.transform);

            Assert.Less(Vector2.Distance(expectedLocal, screenCameraLocal), 0.01f);
        }
    }
}
