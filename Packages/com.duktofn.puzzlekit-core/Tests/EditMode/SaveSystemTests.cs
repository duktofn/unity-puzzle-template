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
    }
}
