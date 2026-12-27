using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Core.Tests.EditMode
{
    public sealed class SaveSystemTests
    {
        private string _tempDir;
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "PuzzleKitTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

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

            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [UnityTest]
        public IEnumerator JsonSaveService_AtomicSaveAndReload_PreservesState() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: true);
            var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));

            using (var writer = new JsonSaveService(_tempDir, config, messageBus: bus))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currentLevelIndex = 7;
                writer.State.currencies["coin"] = 250;
                await writer.SaveAsync(SaveReason.LevelWin, CancellationToken.None);
            }

            Assert.AreEqual(1, saveEvents.Count);
            Assert.IsTrue(saveEvents[0].Succeeded);
            Assert.AreEqual(SaveReason.LevelWin, saveEvents[0].Reason);

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.IsTrue(reader.IsLoaded);
                Assert.AreEqual(7, reader.State.currentLevelIndex);
                Assert.AreEqual(250, reader.State.currencies["coin"]);
            }

            bus.Dispose();
        });

        [UnityTest]
        public IEnumerator JsonSaveService_CorruptedMainFile_RecoversFromBackup() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            string mainPath = Path.Combine(_tempDir, config.FileName);

            using (var writer = new JsonSaveService(_tempDir, config))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currentLevelIndex = 4;
                await writer.SaveAsync(SaveReason.LevelWin, CancellationToken.None);

                writer.State.currentLevelIndex = 5;
                await writer.SaveAsync(SaveReason.LevelWin, CancellationToken.None);
            }

            File.WriteAllText(mainPath, "{corrupted_json!!!");

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.AreEqual(4, reader.State.currentLevelIndex);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_HmacTamperInMainFile_RecoversFromBackup() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            string mainPath = Path.Combine(_tempDir, config.FileName);

            using (var writer = new JsonSaveService(_tempDir, config))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currencies["gem"] = 50;
                await writer.SaveAsync(SaveReason.Transaction, CancellationToken.None);

                writer.State.currencies["gem"] = 60;
                await writer.SaveAsync(SaveReason.Transaction, CancellationToken.None);
            }

            string raw = File.ReadAllText(mainPath);
            string tampered = raw.Replace("\\\"gem\\\":60", "\\\"gem\\\":999999");
            Assert.AreNotEqual(raw, tampered);
            File.WriteAllText(mainPath, tampered);

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.AreEqual(50, reader.State.currencies["gem"]);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_LinearMigration_1To2To3_AndFutureSchemaRejection() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig configV1 = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            using (var writer = new JsonSaveService(_tempDir, configV1))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currentLevelIndex = 2;
                await writer.SaveAsync(SaveReason.LevelWin, CancellationToken.None);
            }

            SaveConfig configV3 = CreateSaveConfig(schemaVersion: 3, obfuscate: false);
            var migrations = new ISaveMigration[]
            {
                new Migration1To2(),
                new Migration2To3()
            };

            using (var readerV3 = new JsonSaveService(_tempDir, configV3, migrations))
            {
                await readerV3.LoadAsync(CancellationToken.None);
                Assert.AreEqual(3, readerV3.State.schemaVersion);
                Assert.AreEqual(2, readerV3.State.currentLevelIndex);
                Assert.AreEqual(123, readerV3.State.currencies["coin"]);
                Assert.AreEqual("migrated_v3", readerV3.State.customSections["mig_tag"]);
                Assert.IsTrue(File.Exists(Path.Combine(_tempDir, configV3.FileName + ".bak")));

                await readerV3.SaveAsync(SaveReason.Manual, CancellationToken.None);
            }

            File.Delete(Path.Combine(_tempDir, configV3.FileName + ".bak"));
            SaveConfig configV2 = CreateSaveConfig(schemaVersion: 2, obfuscate: false);

            LogAssert.Expect(LogType.Error, new Regex("Migration failed"));
            using (var olderClient = new JsonSaveService(_tempDir, configV2))
            {
                await olderClient.LoadAsync(CancellationToken.None);
                Assert.AreEqual(2, olderClient.State.schemaVersion);
                Assert.AreEqual(0, olderClient.State.currentLevelIndex);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_CustomSectionRoundTripAndWipeAll() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: true);
            var section = new TestSaveSection("puzzle_meta", "default") { Value = "custom_42" };

            using (var writer = new JsonSaveService(_tempDir, config))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.RegisterSection(section);
                section.Value = "custom_99";
                await writer.SaveAsync(SaveReason.Manual, CancellationToken.None);
            }

            var restoredSection = new TestSaveSection("puzzle_meta", "default");
            using (var reader = new JsonSaveService(_tempDir, config))
            {
                reader.RegisterSection(restoredSection);
                await reader.LoadAsync(CancellationToken.None);
                Assert.AreEqual("custom_99", restoredSection.Value);

                reader.WipeAll();
                Assert.AreEqual("default", restoredSection.Value);
                Assert.AreEqual(0, reader.State.currentLevelIndex);
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName)));
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName + ".bak")));
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_PreLoadSaveGuard_DoesNotTouchDiskAndReturnsFalse() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            using var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));

            using var service = new JsonSaveService(_tempDir, config, messageBus: bus);

            bool asyncResult = await service.SaveAsync(SaveReason.Manual, CancellationToken.None);
            bool immediateResult = service.SaveImmediate(SaveReason.AppPause);

            Assert.IsFalse(asyncResult);
            Assert.IsFalse(immediateResult);
            Assert.AreEqual(2, saveEvents.Count);
            Assert.IsFalse(saveEvents[0].Succeeded);
            Assert.IsFalse(saveEvents[1].Succeeded);
            Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName)));
        });

        [UnityTest]
        public IEnumerator JsonSaveService_SaveImmediate_WritesSynchronouslyAndPersists() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: true);
            using var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));

            using (var writer = new JsonSaveService(_tempDir, config, messageBus: bus))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.State.currentLevelIndex = 11;
                Assert.IsTrue(writer.SaveImmediate(SaveReason.AppPause));
            }

            Assert.AreEqual(1, saveEvents.Count);
            Assert.IsTrue(saveEvents[0].Succeeded);
            Assert.AreEqual(SaveReason.AppPause, saveEvents[0].Reason);

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.AreEqual(11, reader.State.currentLevelIndex);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_BeginSaveBatch_CoalescesAndSavesOnOuterDispose() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            using var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));

            using (var writer = new JsonSaveService(_tempDir, config, messageBus: bus))
            {
                await writer.LoadAsync(CancellationToken.None);

                using (writer.BeginSaveBatch(autoSaveOnDispose: true))
                {
                    using (writer.BeginSaveBatch(autoSaveOnDispose: true))
                    {
                        writer.State.currencies["coin"] = 100;
                        Assert.IsTrue(await writer.SaveAsync(SaveReason.Transaction, CancellationToken.None));
                        writer.RequestDebouncedSave(SaveReason.SettingsChanged);
                    }

                    Assert.AreEqual(0, saveEvents.Count);
                    writer.State.currencies["coin"] = 200;
                    Assert.IsTrue(await writer.SaveAsync(SaveReason.RewardClaim, CancellationToken.None));
                    Assert.AreEqual(0, saveEvents.Count);
                }

                await UniTask.WaitUntil(() => saveEvents.Count > 0);
                Assert.AreEqual(1, saveEvents.Count);
                Assert.AreEqual(SaveReason.RewardClaim, saveEvents[0].Reason);

                using (writer.BeginSaveBatch(autoSaveOnDispose: false))
                {
                    writer.State.currencies["coin"] = 300;
                    Assert.IsTrue(await writer.SaveAsync(SaveReason.Manual, CancellationToken.None));
                }

                await UniTask.Yield();
                Assert.AreEqual(1, saveEvents.Count);
            }

            using (var reader = new JsonSaveService(_tempDir, config))
            {
                await reader.LoadAsync(CancellationToken.None);
                Assert.AreEqual(200, reader.State.currencies["coin"]);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_WipeAll_InvokesStateReloaded() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            int reloadCount = 0;

            using var service = new JsonSaveService(_tempDir, config);
            service.StateReloaded += () => reloadCount++;

            await service.LoadAsync(CancellationToken.None);
            Assert.AreEqual(1, reloadCount);

            service.State.currentLevelIndex = 5;
            await service.SaveAsync(SaveReason.Manual, CancellationToken.None);

            service.WipeAll();
            Assert.AreEqual(2, reloadCount);
            Assert.AreEqual(0, service.State.currentLevelIndex);
        });

        [UnityTest]
        public IEnumerator JsonSaveService_ThrowingSection_IsIsolatedOnSaveAndLoad() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            var goodSection = new TestSaveSection("good", "init") { Value = "saved_good" };
            var badSaveSection = new ThrowingSaveSection("bad", throwOnSerialize: true, throwOnDeserialize: false);

            using (var writer = new JsonSaveService(_tempDir, config))
            {
                await writer.LoadAsync(CancellationToken.None);
                writer.RegisterSection(goodSection);
                writer.RegisterSection(badSaveSection);
                writer.State.currentLevelIndex = 9;
                writer.State.customSections["bad"] = "seed_bad_payload";

                LogAssert.Expect(LogType.Error, new Regex("Failed serializing section 'bad'"));
                bool saved = await writer.SaveAsync(SaveReason.Manual, CancellationToken.None);
                Assert.IsTrue(saved);
            }

            var restoredGood = new TestSaveSection("good", "init");
            var badLoadSection = new ThrowingSaveSection("bad", throwOnSerialize: false, throwOnDeserialize: true);
            using (var reader = new JsonSaveService(_tempDir, config))
            {
                reader.RegisterSection(restoredGood);
                reader.RegisterSection(badLoadSection);

                LogAssert.Expect(LogType.Error, new Regex("Failed deserializing section 'bad'"));
                await reader.LoadAsync(CancellationToken.None);

                Assert.AreEqual(9, reader.State.currentLevelIndex);
                Assert.AreEqual("saved_good", restoredGood.Value);
                Assert.IsTrue(badLoadSection.WasReset);
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_SaveImmediateAndWipeAllWhileSaveAsyncInFlight_DoesNotDeadlock() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);

            using (var service = new JsonSaveService(_tempDir, config))
            {
                await service.LoadAsync(CancellationToken.None);

                service.State.currentLevelIndex = 10;
                UniTask<bool> inFlightSave = service.SaveAsync(SaveReason.Manual, CancellationToken.None);

                service.State.currentLevelIndex = 42;
                Assert.IsTrue(service.SaveImmediate(SaveReason.AppPause));
                Assert.IsTrue(await inFlightSave);

                using (var reader = new JsonSaveService(_tempDir, config))
                {
                    await reader.LoadAsync(CancellationToken.None);
                    Assert.AreEqual(42, reader.State.currentLevelIndex);
                }

                service.State.currentLevelIndex = 99;
                UniTask<bool> inFlightBeforeWipe = service.SaveAsync(SaveReason.Manual, CancellationToken.None);
                service.WipeAll();
                await inFlightBeforeWipe;

                Assert.AreEqual(0, service.State.currentLevelIndex);
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName)));
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName + ".bak")));
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_CanceledFollowUpSavePreservesEarlierWriteAndWipeAllPreventsResurrection() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);

            using (var service = new JsonSaveService(_tempDir, config))
            {
                await service.LoadAsync(CancellationToken.None);

                service.State.currentLevelIndex = 1;
                UniTask<bool> warmSave = service.SaveAsync(SaveReason.Manual, CancellationToken.None);

                service.State.currentLevelIndex = 7;
                UniTask<bool> earlierSave = service.SaveAsync(SaveReason.LevelWin, CancellationToken.None);

                service.State.currentLevelIndex = 99;
                using var canceledCts = new CancellationTokenSource();
                canceledCts.Cancel();

                bool threwCanceled = false;
                try
                {
                    await service.SaveAsync(SaveReason.SettingsChanged, canceledCts.Token);
                }
                catch (OperationCanceledException)
                {
                    threwCanceled = true;
                }

                Assert.IsTrue(threwCanceled);
                Assert.IsTrue(await warmSave);
                Assert.IsTrue(await earlierSave);

                using (var reader = new JsonSaveService(_tempDir, config))
                {
                    await reader.LoadAsync(CancellationToken.None);
                    Assert.AreEqual(7, reader.State.currentLevelIndex);
                }

                service.State.currentLevelIndex = 50;
                UniTask<bool> queuedBeforeWipeA = service.SaveAsync(SaveReason.Manual, CancellationToken.None);
                service.State.currentLevelIndex = 88;
                UniTask<bool> queuedBeforeWipeB = service.SaveAsync(SaveReason.Manual, CancellationToken.None);

                service.WipeAll();

                await queuedBeforeWipeA;
                await queuedBeforeWipeB;

                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName)));
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName + ".bak")));
                Assert.IsFalse(File.Exists(Path.Combine(_tempDir, config.FileName + ".tmp")));

                using (var afterWipeReader = new JsonSaveService(_tempDir, config))
                {
                    await afterWipeReader.LoadAsync(CancellationToken.None);
                    Assert.AreEqual(0, afterWipeReader.State.currentLevelIndex);
                }
            }
        });

        [UnityTest]
        public IEnumerator JsonSaveService_AlreadyCanceledSaveAsync_DoesNotMutateTouchDiskOrBreakInFlightLoad() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            string mainPath = Path.Combine(_tempDir, config.FileName);
            using var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));
            using var canceledCts = new CancellationTokenSource();
            canceledCts.Cancel();

            int reloadCount = 0;
            using var service = new JsonSaveService(_tempDir, config, messageBus: bus);
            service.StateReloaded += () => reloadCount++;

            bool loadThrewCanceled = false;
            try
            {
                await service.LoadAsync(canceledCts.Token);
            }
            catch (OperationCanceledException)
            {
                loadThrewCanceled = true;
            }

            Assert.IsTrue(loadThrewCanceled);
            Assert.IsFalse(service.IsLoaded);
            Assert.AreEqual(0, reloadCount);

            await service.LoadAsync(CancellationToken.None);
            Assert.AreEqual(1, reloadCount);

            var section = new TestSaveSection("sec", "default") { Value = "unsaved_value" };
            service.RegisterSection(section);
            string updatedBefore = service.State.updatedUtc;

            bool saveThrewCanceled = false;
            try
            {
                await service.SaveAsync(SaveReason.Manual, canceledCts.Token);
            }
            catch (OperationCanceledException)
            {
                saveThrewCanceled = true;
            }

            Assert.IsTrue(saveThrewCanceled);
            Assert.AreEqual(updatedBefore, service.State.updatedUtc);
            Assert.IsFalse(service.State.customSections.ContainsKey("sec"));
            Assert.AreEqual(0, saveEvents.Count);
            Assert.IsFalse(File.Exists(mainPath));
            Assert.IsFalse(File.Exists(mainPath + ".tmp"));
            Assert.IsFalse(File.Exists(mainPath + ".bak"));

            service.State.currentLevelIndex = 17;
            Assert.IsTrue(service.SaveImmediate(SaveReason.LevelWin));
            service.State.currentLevelIndex = 999;

            UniTask inFlightLoad = service.LoadAsync(CancellationToken.None);
            bool concurrentSaveThrew = false;
            try
            {
                await service.SaveAsync(SaveReason.SettingsChanged, canceledCts.Token);
            }
            catch (OperationCanceledException)
            {
                concurrentSaveThrew = true;
            }

            Assert.IsTrue(concurrentSaveThrew);
            await inFlightLoad;
            Assert.AreEqual(2, reloadCount);
            Assert.AreEqual(17, service.State.currentLevelIndex);
        });

        [UnityTest]
        public IEnumerator JsonSaveService_CanceledSaveAsyncInsideBatch_ThrowsAndDoesNotWriteOnBatchDispose() => UniTask.ToCoroutine(async () =>
        {
            SaveConfig config = CreateSaveConfig(schemaVersion: 1, obfuscate: false);
            string mainPath = Path.Combine(_tempDir, config.FileName);
            using var bus = new MessageBus();
            var saveEvents = new List<SaveCompletedMessage>();
            using IDisposable sub = bus.Subscribe<SaveCompletedMessage>(m => saveEvents.Add(m));
            using var canceledCts = new CancellationTokenSource();
            canceledCts.Cancel();

            using var service = new JsonSaveService(_tempDir, config, messageBus: bus);
            await service.LoadAsync(CancellationToken.None);

            var section = new TestSaveSection("batch_sec", "default") { Value = "pending" };
            service.RegisterSection(section);

            bool threwCanceled = false;
            using (service.BeginSaveBatch(autoSaveOnDispose: true))
            {
                service.State.currencies["coin"] = 500;
                try
                {
                    await service.SaveAsync(SaveReason.Transaction, canceledCts.Token);
                }
                catch (OperationCanceledException)
                {
                    threwCanceled = true;
                }
            }

            await UniTask.Yield();

            Assert.IsTrue(threwCanceled);
            Assert.IsFalse(service.State.customSections.ContainsKey("batch_sec"));
            Assert.AreEqual(0, saveEvents.Count);
            Assert.IsFalse(File.Exists(mainPath));
            Assert.IsFalse(File.Exists(mainPath + ".tmp"));
            Assert.IsFalse(File.Exists(mainPath + ".bak"));
        });

        private SaveConfig CreateSaveConfig(int schemaVersion, bool obfuscate)
        {
            SaveConfig config = ScriptableObject.CreateInstance<SaveConfig>();
            _createdObjects.Add(config);
            config.FileName = "save.json";
            config.CurrentSchemaVersion = schemaVersion;
            config.EnableObfuscation = obfuscate;
            config.ObfuscationKey = "TestKey_Secret";
            config.SettingsDebounceSeconds = 0f;
            return config;
        }

        private sealed class Migration1To2 : ISaveMigration
        {
            public int FromVersion => 1;
            public int ToVersion => 2;

            public void Migrate(JObject root)
            {
                var currencies = root["currencies"] as JObject ?? new JObject();
                currencies["coin"] = 123;
                root["currencies"] = currencies;
            }
        }

        private sealed class Migration2To3 : ISaveMigration
        {
            public int FromVersion => 2;
            public int ToVersion => 3;

            public void Migrate(JObject root)
            {
                var sections = root["customSections"] as JObject ?? new JObject();
                sections["mig_tag"] = "migrated_v3";
                root["customSections"] = sections;
            }
        }

        private sealed class TestSaveSection : ISaveSection
        {
            private readonly string _defaultValue;

            public string SectionKey { get; }
            public string Value { get; set; }

            public TestSaveSection(string sectionKey, string defaultValue)
            {
                SectionKey = sectionKey;
                _defaultValue = defaultValue;
                Value = defaultValue;
            }

            public string SerializeJson() => Value;
            public void DeserializeJson(string json) => Value = json;
            public void ResetToDefault() => Value = _defaultValue;
        }

        private sealed class ThrowingSaveSection : ISaveSection
        {
            private readonly bool _throwOnSerialize;
            private readonly bool _throwOnDeserialize;

            public string SectionKey { get; }
            public bool WasReset { get; private set; }

            public ThrowingSaveSection(string sectionKey, bool throwOnSerialize, bool throwOnDeserialize)
            {
                SectionKey = sectionKey;
                _throwOnSerialize = throwOnSerialize;
                _throwOnDeserialize = throwOnDeserialize;
            }

            public string SerializeJson()
            {
                if (_throwOnSerialize)
                {
                    throw new InvalidOperationException("serialize_failed");
                }

                return "ok";
            }

            public void DeserializeJson(string json)
            {
                if (_throwOnDeserialize)
                {
                    throw new InvalidOperationException("deserialize_failed");
                }
            }

            public void ResetToDefault()
            {
                WasReset = true;
            }
        }
    }
}
