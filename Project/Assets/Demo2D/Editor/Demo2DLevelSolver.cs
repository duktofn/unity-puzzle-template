using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.GameEditor;
using UnityEngine;

namespace PuzzleKit.Demo2D.Editor
{
    public sealed class Demo2DLevelSolver : ILevelSolver
    {
        private const int YieldBatchSize = 256;

        public string SolverName => "Demo2D Lights-Out BFS";

        public async UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            LightsOutLevelData data;
            try
            {
                data = JsonUtility.FromJson<LightsOutLevelData>(levelJson);
            }
            catch (Exception ex)
            {
                return new SolverResult(false, -1, false, $"Invalid JSON: {ex.Message}");
            }

            if (data == null || data.width <= 0 || data.height <= 0 || data.cells == null || data.cells.Length != data.width * data.height)
            {
                return new SolverResult(false, -1, false, "Invalid Lights-Out level dimensions or cells.");
            }

            int cellCount = data.width * data.height;
            if (cellCount > 25)
            {
                return new SolverResult(false, -1, false, "Grid exceeds 5x5 bitmask solver limit.");
            }

            int startMask = 0;
            for (int i = 0; i < cellCount; i++)
            {
                if (data.cells[i] != 0)
                {
                    startMask |= 1 << i;
                }
            }

            if (startMask == 0)
            {
                return new SolverResult(true, 0, false, "Already solved (0 moves).");
            }

            int[] toggleMasks = LightsOutBoardLogic.BuildToggleMasks(data.width, data.height);
            Queue<int> queue = new Queue<int>();
            Dictionary<int, int> depthByState = new Dictionary<int, int> { [startMask] = 0 };
            queue.Enqueue(startMask);

            Stopwatch sw = Stopwatch.StartNew();
            int expanded = 0;

            while (queue.Count > 0)
            {
                if ((expanded & (YieldBatchSize - 1)) == 0)
                {
                    ct.ThrowIfCancellationRequested();
                    if (timeout > TimeSpan.Zero && sw.Elapsed >= timeout)
                    {
                        return new SolverResult(false, -1, true, $"Timed out after {expanded} states.");
                    }

                    if (expanded > 0)
                    {
                        await UniTask.Yield(ct);
                    }
                }

                int current = queue.Dequeue();
                int nextDepth = depthByState[current] + 1;
                expanded++;

                for (int i = 0; i < cellCount; i++)
                {
                    int next = current ^ toggleMasks[i];
                    if (next == 0)
                    {
                        bool withinLimit = nextDepth <= data.maxMoves;
                        string summary = withinLimit
                            ? $"Solvable in {nextDepth} move(s) (maxMoves={data.maxMoves})."
                            : $"Requires {nextDepth} move(s), exceeds maxMoves={data.maxMoves}.";
                        return new SolverResult(withinLimit, nextDepth, false, summary);
                    }

                    if (!depthByState.ContainsKey(next))
                    {
                        depthByState[next] = nextDepth;
                        queue.Enqueue(next);
                    }
                }
            }

            return new SolverResult(false, -1, false, $"Unsolvable after exploring {expanded} states.");
        }
    }
}
