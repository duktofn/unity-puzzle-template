using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class UiLogicAndLocalizationTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [UnityTest]
        public IEnumerator HomePopupQueue_OrdersByPriorityDeduplicatesAndRunsSequentially() => UniTask.ToCoroutine(async () =>
        {
            PopupPriorityConfig priorityConfig = ScriptableObject.CreateInstance<PopupPriorityConfig>();
            _createdObjects.Add(priorityConfig);
            SetPrivateField(priorityConfig, "_orderedPopupIds", new List<string> { "daily", "event", "rate" });

            var queue = new HomePopupQueue(priorityConfig);
            var executionOrder = new List<string>();
            int activeConcurrency = 0;
            int maxConcurrency = 0;

            Func<string, Func<CancellationToken, UniTask>> makePopup = id => async ct =>
            {
                activeConcurrency++;
                if (activeConcurrency > maxConcurrency)
                {
                    maxConcurrency = activeConcurrency;
                }

                await UniTask.Yield(ct);
                executionOrder.Add(id);
                activeConcurrency--;
            };

            Assert.IsTrue(queue.Enqueue("rate", makePopup("rate")));
            Assert.IsTrue(queue.Enqueue("unknown", makePopup("unknown")));
            Assert.IsTrue(queue.Enqueue("daily", makePopup("daily")));
            Assert.IsFalse(queue.Enqueue("daily", makePopup("daily_dup")));
            Assert.IsTrue(queue.Enqueue("event", makePopup("event")));
            Assert.AreEqual(4, queue.PendingCount);

            await queue.ProcessAllAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "daily", "event", "rate", "unknown" }, executionOrder);
            Assert.AreEqual(1, maxConcurrency);
            Assert.AreEqual(0, queue.PendingCount);
            Assert.IsFalse(queue.IsProcessing);
        });

        [Test]
        public void AndroidBackHandler_ResolvesPopupThenPauseThenExitStack()
        {
            var handler = new AndroidBackHandler();
            var events = new List<string>();

            handler.SetHomeExitHandler(() => events.Add("exit"));
            handler.SetGameplayPauseHandler(() => events.Add("pause"));

            handler.PushPopup(() => events.Add("popup1"));
            IDisposable popup2Token = handler.PushPopup(() => events.Add("popup2"));
            handler.PushPopup(() => events.Add("popup3"));

            Assert.AreEqual(3, handler.ActivePopupCount);
            popup2Token.Dispose();
            Assert.AreEqual(2, handler.ActivePopupCount);

            Assert.IsTrue(handler.HandleBack());
            Assert.IsTrue(handler.HandleBack());
            Assert.IsTrue(handler.HandleBack());

            handler.SetGameplayPauseHandler(null);
            Assert.IsTrue(handler.HandleBack());

            handler.SetHomeExitHandler(null);
            Assert.IsFalse(handler.HandleBack());

            CollectionAssert.AreEqual(new[] { "popup3", "popup1", "pause", "exit" }, events);
        }

        [TestCase(9f / 19.5f)]
        [TestCase(9f / 21f)]
        [TestCase(3f / 4f)]
        [TestCase(19.5f / 9f)]
        public void BoardViewportFitter_CalculateOrthoSize_CoversBoardAcrossAspects(float aspect)
        {
            var bounds = new Bounds(Vector3.zero, new Vector3(6f, 8f, 1f));
            var viewport = new Rect(0.05f, 0.12f, 0.9f, 0.72f);
            const float padding = 0.25f;

            float orthoSize = BoardViewportFitter.CalculateOrthoSize(bounds, viewport, aspect, padding);
            float visibleHeight = orthoSize * 2f;
            float visibleWidth = visibleHeight * aspect;

            Assert.GreaterOrEqual(visibleHeight * viewport.height + 0.001f, bounds.size.y + padding * 2f);
            Assert.GreaterOrEqual(visibleWidth * viewport.width + 0.001f, bounds.size.x + padding * 2f);
        }

        [TestCase(9f / 19.5f)]
        [TestCase(9f / 21f)]
        [TestCase(3f / 4f)]
        [TestCase(21f / 9f)]
        public void BoardViewportFitter_CalculatePerspectiveDistance_CoversBoardAcrossAspects(float aspect)
        {
            var bounds = new Bounds(Vector3.zero, new Vector3(6f, 8f, 2f));
            var viewport = new Rect(0.05f, 0.12f, 0.9f, 0.72f);
            const float fov = 60f;
            const float padding = 0.5f;

            float distance = BoardViewportFitter.CalculatePerspectiveDistance(bounds, viewport, fov, aspect, padding);
            float distanceToFrontFace = distance - bounds.extents.z;
            float visibleHeight = 2f * distanceToFrontFace * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float visibleWidth = visibleHeight * aspect;

            Assert.GreaterOrEqual(visibleHeight * viewport.height + 0.001f, bounds.size.y + padding * 2f);
            Assert.GreaterOrEqual(visibleWidth * viewport.width + 0.001f, bounds.size.x + padding * 2f);
        }

        [Test]
        public void CsvLocalizationService_LookupQuotedCommasFallbacksAndLocaleChanged()
        {
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();
            _createdObjects.Add(config);
            SetPrivateField(config, "_defaultLocale", "en");

            var service = new CsvLocalizationService(config);
            service.LoadCsv(
                "key,en,vi\n" +
                "play,\"Play, Now\",\"Chơi, Ngay\"\n" +
                "en_only,Only English,\n" +
                "fmt,Level {0},Màn {0}\n");

            Assert.AreEqual("en", service.CurrentLocale);
            Assert.AreEqual("Play, Now", service.Get("play"));
            Assert.AreEqual("Level 5", service.Get("fmt", 5));
            Assert.AreEqual("[missing_key]", service.Get("missing_key"));

            int changedCount = 0;
            service.LocaleChanged += () => changedCount++;

            service.SetLocale("en");
            Assert.AreEqual(0, changedCount);

            service.SetLocale("vi");
            Assert.AreEqual(1, changedCount);
            Assert.AreEqual("vi", service.CurrentLocale);
            Assert.AreEqual("Chơi, Ngay", service.Get("play"));
            Assert.AreEqual("Only English", service.Get("en_only"));
            Assert.AreEqual("Màn 5", service.Get("fmt", 5));
            Assert.AreEqual("[missing_key]", service.Get("missing_key"));
        }

        [Test]
        public void CsvLocalizationService_SyncFromSaveAndUnquotedMidFieldQuote_WorkCorrectly()
        {
            LocalizationConfig config = ScriptableObject.CreateInstance<LocalizationConfig>();
            _createdObjects.Add(config);
            SetPrivateField(config, "_defaultLocale", "en");

            var saveService = new StubSaveService();
            using var service = new CsvLocalizationService(config, saveService);
            service.LoadCsv(
                "key,en,vi\n" +
                "inch,5\" screen,Màn 5\"\n" +
                "next,Hello,Xin chào\n");

            Assert.AreEqual("5\" screen", service.Get("inch"));
            Assert.AreEqual("Hello", service.Get("next"));

            int changedCount = 0;
            service.LocaleChanged += () => changedCount++;

            saveService.State.settings.localeCode = "vi";
            saveService.RaiseStateReloaded();

            Assert.AreEqual("vi", service.CurrentLocale);
            Assert.AreEqual(1, changedCount);
            Assert.AreEqual("Xin chào", service.Get("next"));

            saveService.State.settings.localeCode = string.Empty;
            service.SyncFromSave();

            Assert.AreEqual("en", service.CurrentLocale);
            Assert.AreEqual(2, changedCount);
        }

        [Test]
        public void AudioService_SuspensionRefCounting_LinearToDecibels_AndNaNGuard()
        {
            var saveService = new StubSaveService();
            using var audio = new AudioService(saveService);

            Assert.IsFalse(audio.IsSuspended);
            audio.SetSuspended("FullscreenAd", true);
            audio.SetSuspended("AppBackground", true);
            Assert.IsTrue(audio.IsSuspended);

            audio.SetSuspended("FullscreenAd", false);
            Assert.IsTrue(audio.IsSuspended);

            audio.SetSuspended("AppBackground", false);
            Assert.IsFalse(audio.IsSuspended);

            Assert.AreEqual(0f, AudioService.LinearToDecibels(1f), 0.001f);
            Assert.AreEqual(-80f, AudioService.LinearToDecibels(0f), 0.001f);
            Assert.AreEqual(-6.02f, AudioService.LinearToDecibels(0.5f), 0.05f);
            Assert.AreEqual(-80f, AudioService.LinearToDecibels(float.NaN), 0.001f);

            audio.MasterVolume = 0.7f;
            audio.MusicVolume = 0.6f;
            audio.SfxVolume = 0.5f;

            audio.MasterVolume = float.NaN;
            audio.MusicVolume = float.NaN;
            audio.SfxVolume = float.NaN;

            Assert.AreEqual(0.7f, audio.MasterVolume, 0.001f);
            Assert.AreEqual(0.6f, audio.MusicVolume, 0.001f);
            Assert.AreEqual(0.5f, audio.SfxVolume, 0.001f);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private sealed class StubSaveService : ISaveService
        {
            public bool IsLoaded => true;
            public PlayerSaveState State { get; } = new PlayerSaveState();
            public event Action StateReloaded;

            public void RaiseStateReloaded() => StateReloaded?.Invoke();
            public UniTask LoadAsync(CancellationToken ct) => UniTask.CompletedTask;
            public UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct) => UniTask.FromResult(true);
            public bool SaveImmediate(SaveReason reason) => true;
            public IDisposable BeginSaveBatch(bool autoSaveOnDispose = true) => new DummyDisposable();
            public void RegisterSection(ISaveSection section) { }
            public void UnregisterSection(string sectionKey) { }
            public void RequestDebouncedSave(SaveReason reason) { }
            public void WipeAll() => StateReloaded?.Invoke();

            private sealed class DummyDisposable : IDisposable
            {
                public void Dispose() { }
            }
        }
    }
}
