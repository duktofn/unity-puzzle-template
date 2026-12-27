using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PuzzleKit.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.GameEditor.Tests.EditMode
{
    public sealed class GameEditorTests
    {
        private readonly List<string> _tempAssetFolders = new List<string>();
        private readonly List<string> _tempDirectories = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _tempAssetFolders.Count; i++)
            {
                string assetFolder = _tempAssetFolders[i];
                if (AssetDatabase.IsValidFolder(assetFolder))
                {
                    AssetDatabase.DeleteAsset(assetFolder);
                }

                string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, assetFolder.Substring("Assets/".Length)));
                if (Directory.Exists(fullPath))
                {
                    Directory.Delete(fullPath, true);
                }

                string metaPath = fullPath + ".meta";
                if (File.Exists(metaPath))
                {
                    File.Delete(metaPath);
                }
            }

            _tempAssetFolders.Clear();

            for (int i = 0; i < _tempDirectories.Count; i++)
            {
                if (Directory.Exists(_tempDirectories[i]))
                {
                    Directory.Delete(_tempDirectories[i], true);
                }
            }

            _tempDirectories.Clear();
        }

        [UnityTest]
        public IEnumerator BuildPublishBundle_AndLocalPublisher_NormalizesFlatFilesAndCleansStaleJson() => UniTask.ToCoroutine(async () =>
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            string workspaceFullPath = Path.GetFullPath(Path.Combine(Application.dataPath, workspaceAssetPath.Substring("Assets/".Length)));
            File.WriteAllText(Path.Combine(workspaceFullPath, "level_001.json"), "{\"grid\":1}");

            LevelManifest flatManifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor
                    {
                        id = "demo2d_001",
                        index = 0,
                        difficulty = 1,
                        file = "level_001.json",
                        hash = LevelManifestDiffer.ComputeHash("{\"grid\":1}")
                    }
                }
            };
            File.WriteAllText(Path.Combine(workspaceFullPath, "levels_manifest.json"), JsonConvert.SerializeObject(flatManifest));

            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);
            workspace.Load();

            PublishBundle bundle = workspace.BuildPublishBundle();

            Assert.AreEqual("level_001.json", workspace.Documents[0].Descriptor.file);
            Assert.IsTrue(bundle.LevelFiles.ContainsKey("levels/level_001.json"));

            LevelManifest publishedManifest = JsonConvert.DeserializeObject<LevelManifest>(bundle.ManifestJson);
            Assert.AreEqual(1, publishedManifest.levels.Count);
            Assert.AreEqual("levels/level_001.json", publishedManifest.levels[0].file);

            string publishDir = CreateTempExternalDirectory();
            string staleDir = Path.Combine(publishDir, "levels");
            Directory.CreateDirectory(staleDir);
            string stalePath = Path.Combine(staleDir, "stale_old.json");
            File.WriteAllText(stalePath, "{\"stale\":true}");

            LocalFolderLevelPublisher publisher = new LocalFolderLevelPublisher(publishDir);
            PublishResult result = await publisher.PublishAsync(bundle, CancellationToken.None);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsFalse(File.Exists(stalePath));

            LevelManifest diskManifest = JsonConvert.DeserializeObject<LevelManifest>(File.ReadAllText(Path.Combine(publishDir, "levels_manifest.json")));
            string expectedLevelPath = Path.Combine(publishDir, diskManifest.levels[0].file.Replace('/', Path.DirectorySeparatorChar));
            Assert.AreEqual("levels/level_001.json", diskManifest.levels[0].file);
            Assert.IsTrue(File.Exists(expectedLevelPath));
            Assert.AreEqual("{\"grid\":1}", File.ReadAllText(expectedLevelPath));
        });

        [Test]
        public void AddRenameAdd_SaveAll_WritesTwoDistinctFilesAndRejectsPathCollisions()
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);

            LevelDocument first = workspace.AddLevel("{\"id\":1}");
            first.Descriptor.id = "custom_001";
            LevelDocument second = workspace.AddLevel("{\"id\":2}");
            second.Descriptor.id = "level_001";

            workspace.SaveAll();

            Assert.AreEqual("levels/custom_001.json", first.Descriptor.file);
            Assert.AreEqual("levels/level_001.json", second.Descriptor.file);
            Assert.IsTrue(File.Exists(first.FilePath));
            Assert.IsTrue(File.Exists(second.FilePath));
            Assert.AreEqual("{\"id\":1}", File.ReadAllText(first.FilePath));
            Assert.AreEqual("{\"id\":2}", File.ReadAllText(second.FilePath));

            second.Descriptor.file = first.Descriptor.file;
            Assert.Throws<InvalidOperationException>(() => workspace.SaveAll());
            Assert.Throws<InvalidOperationException>(() => workspace.BuildPublishBundle());
        }

        [Test]
        public void DeleteAndReaddSameId_SaveAll_PreservesNewlyWrittenFile()
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);

            LevelDocument initial = workspace.AddLevel("{\"v\":1}");
            workspace.SaveAll();
            string initialId = initial.Descriptor.id;

            workspace.DeleteLevel(0);
            LevelDocument replacement = workspace.AddLevel("{\"v\":2}");
            Assert.AreEqual(initialId, replacement.Descriptor.id);

            workspace.SaveAll();

            Assert.IsTrue(File.Exists(replacement.FilePath));
            Assert.AreEqual("{\"v\":2}", File.ReadAllText(replacement.FilePath));
        }

        [Test]
        public void IsPathInsideDirectory_RejectsTraversalPrefixCollisionsAndDirectoryRoots()
        {
            string root = Path.Combine(Path.GetTempPath(), "pk_root_foo");
            string sibling = Path.Combine(Path.GetTempPath(), "pk_root_foobar", "level_001.json");

            Assert.IsTrue(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "levels", "level_001.json"), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "..", "escape.json"), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(sibling, root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory("./", root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "./"), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "."), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "levels", "./"), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.GetFullPath(Path.Combine(root, "levels", "./")), root));
            Assert.IsFalse(GameEditorWorkspace.IsPathInsideDirectory(Path.Combine(root, "levels", " "), root));

            Assert.IsTrue(GameEditorWorkspace.IsValidAssetsRelativePath("Assets/Demo2D/Levels"));
            Assert.IsFalse(GameEditorWorkspace.IsValidAssetsRelativePath("Assets//Levels"));
            Assert.IsFalse(GameEditorWorkspace.IsValidAssetsRelativePath("Assets/C:/escape"));
            Assert.IsFalse(GameEditorWorkspace.IsValidAssetsRelativePath("Assets/D:/Projects/Packages/core"));
            Assert.IsFalse(GameEditorWorkspace.IsValidAssetsRelativePath("Packages/com.duktofn.puzzlekit-core"));
        }

        [Test]
        public void Load_WhenWorkspaceBFails_ClearsPreviousRemoteConfigAndLeavesNoPartialDocuments()
        {
            string workspaceA = CreateTempWorkspaceFolder();
            string workspaceB = CreateTempWorkspaceFolder();

            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceA);
            workspace.AddLevel("{\"from\":\"A\"}");
            workspace.RemoteConfig.configVersion = "ws_a_v1";
            workspace.RemoteConfig.priceOverrides["pack_a"] = JToken.FromObject(99);
            workspace.SaveAll();

            workspace.Load();
            Assert.AreEqual(1, workspace.Documents.Count);
            Assert.AreEqual("ws_a_v1", workspace.RemoteConfig.configVersion);

            string workspaceBFullPath = Path.GetFullPath(Path.Combine(Application.dataPath, workspaceB.Substring("Assets/".Length)));
            Directory.CreateDirectory(Path.Combine(workspaceBFullPath, "levels"));
            File.WriteAllText(Path.Combine(workspaceBFullPath, "levels", "valid_001.json"), "{\"from\":\"B1\"}");

            LevelManifest badManifest = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    new LevelDescriptor
                    {
                        id = "valid_001",
                        index = 0,
                        difficulty = 1,
                        file = "levels/valid_001.json"
                    },
                    new LevelDescriptor
                    {
                        id = "../escape_002",
                        index = 1,
                        difficulty = 2,
                        file = "levels/escape_002.json"
                    }
                }
            };
            File.WriteAllText(Path.Combine(workspaceBFullPath, "levels_manifest.json"), JsonConvert.SerializeObject(badManifest));

            workspace.SetWorkspacePath(workspaceB);
            Assert.Throws<InvalidOperationException>(() => workspace.Load());

            Assert.AreEqual(0, workspace.Documents.Count);
            Assert.AreEqual(0, workspace.Manifest.levels.Count);
            Assert.AreEqual(new RemoteConfigData().configVersion, workspace.RemoteConfig.configVersion);
            Assert.AreEqual(0, workspace.RemoteConfig.priceOverrides.Count);
        }

        [Test]
        public void ReloadRemoteConfig_PreservesUnsavedLevelEdits()
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);

            LevelDocument first = workspace.AddLevel("{\"v\":1}");
            workspace.RemoteConfig.configVersion = "v1";
            workspace.SaveAll();

            first.PayloadJson = "{\"v\":999}";
            first.IsDirty = true;
            LevelDocument unsaved = workspace.AddLevel("{\"v\":2}");

            RemoteConfigData diskConfig = new RemoteConfigData { configVersion = "v2" };
            diskConfig.priceOverrides["bundle_starter"] = JToken.FromObject(500);
            File.WriteAllText(
                Path.Combine(workspace.ResolveWorkspaceFullPath(), "remote_config.json"),
                JsonConvert.SerializeObject(diskConfig));

            workspace.ReloadRemoteConfig();

            Assert.AreEqual("v2", workspace.RemoteConfig.configVersion);
            Assert.AreEqual(500, workspace.RemoteConfig.priceOverrides["bundle_starter"].Value<int>());
            Assert.AreEqual(2, workspace.Documents.Count);
            Assert.AreEqual("{\"v\":999}", workspace.Documents[0].PayloadJson);
            Assert.IsTrue(workspace.Documents[0].IsDirty);
            Assert.AreSame(unsaved, workspace.Documents[1]);
        }

        [UnityTest]
        public IEnumerator BatchSolverRunner_IsolatesThrowingLevelAndDistinguishesTimeoutFromCancellation() => UniTask.ToCoroutine(async () =>
        {
            List<LevelDocument> docs = new List<LevelDocument>
            {
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_ok" }, PayloadJson = "ok" },
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_throw" }, PayloadJson = "throw" },
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_timeout" }, PayloadJson = "timeout" },
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_after" }, PayloadJson = "ok" }
            };

            StubLevelSolver solver = new StubLevelSolver();
            BatchSolverReport report = await BatchSolverRunner.RunAsync(
                solver,
                docs,
                TimeSpan.FromMilliseconds(40),
                CancellationToken.None);

            Assert.AreEqual(4, report.TotalCount);
            Assert.AreEqual(2, report.SolvableCount);
            Assert.AreEqual(1, report.UnsolvableCount);
            Assert.AreEqual(1, report.TimedOutCount);
            Assert.IsTrue(report.ResultsByLevelId["lvl_ok"].IsSolvable);
            Assert.IsFalse(report.ResultsByLevelId["lvl_throw"].IsSolvable);
            Assert.IsFalse(report.ResultsByLevelId["lvl_throw"].TimedOut);
            StringAssert.Contains("boom", report.ResultsByLevelId["lvl_throw"].Summary);
            Assert.IsTrue(report.ResultsByLevelId["lvl_timeout"].TimedOut);
            Assert.IsTrue(report.ResultsByLevelId["lvl_after"].IsSolvable);

            using CancellationTokenSource outerCts = new CancellationTokenSource();
            List<LevelDocument> cancelDocs = new List<LevelDocument>
            {
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_cancel" }, PayloadJson = "cancel" },
                new LevelDocument { Descriptor = new LevelDescriptor { id = "lvl_never" }, PayloadJson = "ok" }
            };

            CancelingLevelSolver cancelingSolver = new CancelingLevelSolver(outerCts);
            bool canceled = false;
            try
            {
                await BatchSolverRunner.RunAsync(cancelingSolver, cancelDocs, TimeSpan.FromSeconds(5), outerCts.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Assert.IsTrue(canceled);
            Assert.AreEqual(1, cancelingSolver.CallCount);
        });

        [Test]
        public void BulkExportJson_RejectsDuplicateAndCaseCollidingIdsWithoutWritingFiles()
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);

            LevelDocument first = workspace.AddLevel("{\"v\":0}");
            first.Descriptor.id = "level_000";
            LevelDocument second = workspace.AddLevel("{\"v\":1}");
            second.Descriptor.id = "level_alpha";
            LevelDocument third = workspace.AddLevel("{\"v\":2}");
            third.Descriptor.id = "level_alpha";

            string duplicateExportDir = CreateTempExternalDirectory();
            Assert.Throws<InvalidOperationException>(() => workspace.BulkExportJson(duplicateExportDir));
            Assert.AreEqual(0, Directory.GetFiles(duplicateExportDir).Length);

            third.Descriptor.id = "LEVEL_ALPHA";

            string caseCollisionExportDir = CreateTempExternalDirectory();
            Assert.Throws<InvalidOperationException>(() => workspace.BulkExportJson(caseCollisionExportDir));
            Assert.AreEqual(0, Directory.GetFiles(caseCollisionExportDir).Length);
        }

        [Test]
        public void AddLevel_AndLoad_AvoidCaseCollidingIdsAndStripNullManifestEntries()
        {
            string workspaceAssetPath = CreateTempWorkspaceFolder();
            GameEditorWorkspace workspace = new GameEditorWorkspace();
            workspace.SetWorkspacePath(workspaceAssetPath);

            LevelDocument first = workspace.AddLevel("{\"v\":1}");
            first.Descriptor.id = "LEVEL_002";

            LevelDocument second = workspace.AddLevel("{\"v\":2}");

            Assert.IsFalse(string.Equals(first.Descriptor.id, second.Descriptor.id, StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual("level_003", second.Descriptor.id);

            workspace.SaveAll();

            string exportDir = CreateTempExternalDirectory();
            Assert.AreEqual(2, workspace.BulkExportJson(exportDir));
            Assert.AreEqual(2, Directory.GetFiles(exportDir, "*.json").Length);

            LevelManifest manifestWithNulls = new LevelManifest
            {
                levels = new List<LevelDescriptor>
                {
                    null,
                    new LevelDescriptor { id = "LEVEL_002", file = "levels/LEVEL_002.json" },
                    null,
                    new LevelDescriptor { id = string.Empty }
                }
            };
            File.WriteAllText(
                Path.Combine(workspace.ResolveWorkspaceFullPath(), "levels_manifest.json"),
                JsonConvert.SerializeObject(manifestWithNulls));

            workspace.Load();

            Assert.AreEqual(2, workspace.Documents.Count);
            Assert.AreEqual(workspace.Documents.Count, workspace.Manifest.levels.Count);
            Assert.AreEqual("LEVEL_002", workspace.Documents[0].Descriptor.id);
            Assert.AreEqual("level_003", workspace.Documents[1].Descriptor.id);
            Assert.AreSame(workspace.Documents[0].Descriptor, workspace.Manifest.levels[0]);
            Assert.AreSame(workspace.Documents[1].Descriptor, workspace.Manifest.levels[1]);
        }

        private string CreateTempWorkspaceFolder()
        {
            string folderName = "__GameEditorTests_" + Guid.NewGuid().ToString("N");
            string assetPath = "Assets/" + folderName;
            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, folderName));
            Directory.CreateDirectory(fullPath);
            _tempAssetFolders.Add(assetPath);
            return assetPath;
        }

        private string CreateTempExternalDirectory()
        {
            string dir = Path.Combine(Path.GetTempPath(), "PuzzleKitGameEditorTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            _tempDirectories.Add(dir);
            return dir;
        }

        private sealed class StubLevelSolver : ILevelSolver
        {
            public string SolverName => "Stub";

            public async UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
            {
                if (levelJson == "throw")
                {
                    throw new InvalidOperationException("boom");
                }

                if (levelJson == "timeout")
                {
                    await UniTask.Delay(TimeSpan.FromSeconds(5), DelayType.Realtime, PlayerLoopTiming.Update, ct);
                }

                return new SolverResult(true, 3, false, "solved");
            }
        }

        private sealed class CancelingLevelSolver : ILevelSolver
        {
            private readonly CancellationTokenSource _outerCts;
            public int CallCount { get; private set; }
            public string SolverName => "Canceling";

            public CancelingLevelSolver(CancellationTokenSource outerCts)
            {
                _outerCts = outerCts;
            }

            public UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
            {
                CallCount++;
                _outerCts.Cancel();
                ct.ThrowIfCancellationRequested();
                return UniTask.FromResult(new SolverResult(true, 1, false, "unexpected"));
            }
        }
    }
}
