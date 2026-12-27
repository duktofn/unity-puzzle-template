using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PuzzleKit.GameEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PuzzleKit.Demo3D.Editor.Tests
{
    public sealed class Demo3DEditorTests
    {
        [Test]
        public void ValidatePayload_RejectsAlreadySolvedBoard()
        {
            Demo3DLevelEditorModule module = new Demo3DLevelEditorModule();
            string solvedJson = JsonUtility.ToJson(new StackSortLevelData
            {
                stackCapacity = 3,
                maxMoves = 8,
                stacks = new List<StackColumnData>
                {
                    new StackColumnData { blocks = new List<int> { 1, 1, 1 } },
                    new StackColumnData { blocks = new List<int> { 2, 2, 2 } },
                    new StackColumnData { blocks = new List<int>() }
                }
            });

            bool valid = module.ValidatePayload(solvedJson, out string error);

            Assert.IsFalse(valid);
            Assert.IsFalse(string.IsNullOrWhiteSpace(error));
        }

        [Test]
        public void OnDrawLevelInspector_DoesNotOverwriteDemo2DJson()
        {
            Demo3DLevelEditorModule module = new Demo3DLevelEditorModule();
            const string demo2DJson = "{\"width\":3,\"height\":3,\"maxMoves\":3,\"cells\":[0,1,0,1,1,1,0,1,0]}";
            LevelDocument doc = new LevelDocument
            {
                PayloadJson = demo2DJson,
                IsDirty = false
            };

            InvokeInspectorAllowingOnlyNonGuiContextError(() => module.OnDrawLevelInspector(doc));

            Assert.AreEqual(demo2DJson, doc.PayloadJson);
            Assert.IsFalse(doc.IsDirty);
        }

        [Test]
        public void OnDrawLevelInspector_HandlesInvalidJsonWithoutParseException()
        {
            Demo3DLevelEditorModule module = new Demo3DLevelEditorModule();
            const string invalidJson = "{invalid json";
            LevelDocument doc = new LevelDocument
            {
                PayloadJson = invalidJson,
                IsDirty = false
            };

            InvokeInspectorAllowingOnlyNonGuiContextError(() => module.OnDrawLevelInspector(doc));

            Assert.AreEqual(invalidJson, doc.PayloadJson);
            Assert.IsFalse(doc.IsDirty);
        }

        [UnityTest]
        public IEnumerator Solver_SolvesLevel001WithinMaxMoves() => UniTask.ToCoroutine(async () =>
        {
            Demo3DLevelSolver solver = new Demo3DLevelSolver();
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Demo3D/Levels/level_001.json"));

            SolverResult result = await solver.SolveAsync(json, TimeSpan.FromSeconds(2), CancellationToken.None);

            Assert.IsTrue(result.IsSolvable);
            Assert.IsFalse(result.TimedOut);
            Assert.Greater(result.MinMoves, 0);
            Assert.LessOrEqual(result.MinMoves, 8);
        });

        private static void InvokeInspectorAllowingOnlyNonGuiContextError(Action action)
        {
            try
            {
                action();
            }
            catch (ArgumentException ex) when (ex.Message.IndexOf("OnGUI", StringComparison.OrdinalIgnoreCase) >= 0)
            {
            }
            catch (NullReferenceException ex) when (ex.StackTrace != null && ex.StackTrace.IndexOf("UnityEditor.EditorGUILayout", StringComparison.Ordinal) >= 0)
            {
            }
        }
    }
}
