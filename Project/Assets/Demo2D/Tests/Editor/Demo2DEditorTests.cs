using System;
using System.Threading;
using NUnit.Framework;
using PuzzleKit.GameEditor;
using UnityEngine;

namespace PuzzleKit.Demo2D.Editor.Tests
{
    public sealed class Demo2DEditorTests
    {
        [Test]
        public void ValidatePayload_RejectsAlreadySolvedBoard()
        {
            Demo2DLevelEditorModule module = new Demo2DLevelEditorModule();
            string solvedJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 3,
                height = 3,
                maxMoves = 3,
                cells = new int[9]
            });

            bool valid = module.ValidatePayload(solvedJson, out string error);

            Assert.IsFalse(valid);
            Assert.IsFalse(string.IsNullOrWhiteSpace(error));
        }

        [Test]
        public void OnDrawLevelInspector_DoesNotOverwriteDemo3DJson()
        {
            Demo2DLevelEditorModule module = new Demo2DLevelEditorModule();
            const string demo3DJson = "{\"stackCapacity\":3,\"maxMoves\":8,\"stacks\":[{\"blocks\":[1,2,1]},{\"blocks\":[2,1,2]},{\"blocks\":[]}]}";
            LevelDocument doc = new LevelDocument
            {
                PayloadJson = demo3DJson,
                IsDirty = false
            };

            InvokeInspectorAllowingOnlyNonGuiContextError(() => module.OnDrawLevelInspector(doc));

            Assert.AreEqual(demo3DJson, doc.PayloadJson);
            Assert.IsFalse(doc.IsDirty);
        }

        [Test]
        public void OnDrawLevelInspector_HandlesInvalidJsonWithoutParseException()
        {
            Demo2DLevelEditorModule module = new Demo2DLevelEditorModule();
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

        [Test]
        public void Solver_Solves5x5BoardOptimallyAndDetectsUnsolvable()
        {
            Demo2DLevelSolver solver = new Demo2DLevelSolver();

            int[] solvableCells = new int[25];
            (int x, int y)[] presses = { (0, 0), (4, 0), (2, 2), (0, 4), (4, 4) };
            for (int i = 0; i < presses.Length; i++)
            {
                ToggleCross(solvableCells, 5, 5, presses[i].x, presses[i].y);
            }

            string solvableJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 5,
                height = 5,
                maxMoves = 5,
                cells = solvableCells
            });

            SolverResult solvableResult = solver
                .SolveAsync(solvableJson, TimeSpan.FromSeconds(2), CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            Assert.IsTrue(solvableResult.IsSolvable);
            Assert.IsFalse(solvableResult.TimedOut);
            Assert.AreEqual(5, solvableResult.MinMoves);

            int[] unsolvableCells = new int[25];
            unsolvableCells[0] = 1;
            string unsolvableJson = JsonUtility.ToJson(new LightsOutLevelData
            {
                width = 5,
                height = 5,
                maxMoves = 25,
                cells = unsolvableCells
            });

            SolverResult unsolvableResult = solver
                .SolveAsync(unsolvableJson, TimeSpan.FromSeconds(2), CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            Assert.IsFalse(unsolvableResult.IsSolvable);
            Assert.IsFalse(unsolvableResult.TimedOut);
            Assert.AreEqual(-1, unsolvableResult.MinMoves);
        }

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

        private static void ToggleCross(int[] cells, int width, int height, int x, int y)
        {
            Flip(cells, width, height, x, y);
            Flip(cells, width, height, x - 1, y);
            Flip(cells, width, height, x + 1, y);
            Flip(cells, width, height, x, y - 1);
            Flip(cells, width, height, x, y + 1);
        }

        private static void Flip(int[] cells, int width, int height, int x, int y)
        {
            if (x >= 0 && x < width && y >= 0 && y < height)
            {
                cells[y * width + x] ^= 1;
            }
        }
    }
}
