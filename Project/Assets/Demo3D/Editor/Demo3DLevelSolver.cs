using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.GameEditor;
using UnityEngine;

namespace PuzzleKit.Demo3D.Editor
{
    public sealed class Demo3DLevelSolver : ILevelSolver
    {
        private const int YieldBatchSize = 256;
        private const int MaxVisitedStates = 100_000;

        public string SolverName => "Demo3D Stack Sort BFS";

        public async UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            StackSortLevelData data;
            try
            {
                data = JsonUtility.FromJson<StackSortLevelData>(levelJson);
            }
            catch (Exception ex)
            {
                return new SolverResult(false, -1, false, $"Invalid JSON: {ex.Message}");
            }

            if (data == null || data.stackCapacity < 2 || data.stacks == null || data.stacks.Count < 2)
            {
                return new SolverResult(false, -1, false, "Invalid Stack Sort level data.");
            }

            int capacity = data.stackCapacity;
            int stackCount = data.stacks.Count;
            int[][] startState = new int[stackCount][];
            for (int i = 0; i < stackCount; i++)
            {
                List<int> src = data.stacks[i]?.blocks;
                if (src != null && src.Count > capacity)
                {
                    return new SolverResult(false, -1, false, $"Stack {i} exceeds stackCapacity.");
                }

                startState[i] = src != null ? src.ToArray() : Array.Empty<int>();
            }

            if (IsSolved(startState, capacity))
            {
                return new SolverResult(true, 0, false, "Already solved (0 moves).");
            }

            Queue<(int[][] State, int Depth)> queue = new Queue<(int[][], int)>();
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            string[] sortBuffer = new string[stackCount];
            StringBuilder sb = new StringBuilder(64);

            string startKey = Canonicalize(startState, sortBuffer, sb);
            visited.Add(startKey);
            queue.Enqueue((startState, 0));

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

                (int[][] current, int depth) = queue.Dequeue();
                int nextDepth = depth + 1;
                expanded++;

                for (int from = 0; from < stackCount; from++)
                {
                    int[] src = current[from];
                    if (src.Length == 0 || IsUniformFull(src, capacity))
                    {
                        continue;
                    }

                    int topColor = src[src.Length - 1];
                    bool srcUniform = IsUniform(src);
                    bool usedEmptyTarget = false;

                    for (int to = 0; to < stackCount; to++)
                    {
                        if (from == to)
                        {
                            continue;
                        }

                        int[] dst = current[to];
                        if (dst.Length >= capacity)
                        {
                            continue;
                        }

                        if (dst.Length == 0)
                        {
                            if (srcUniform || usedEmptyTarget)
                            {
                                continue;
                            }

                            usedEmptyTarget = true;
                        }
                        else if (dst[dst.Length - 1] != topColor)
                        {
                            continue;
                        }

                        int[][] next = ApplyMove(current, from, to);
                        if (IsSolved(next, capacity))
                        {
                            bool withinLimit = nextDepth <= data.maxMoves;
                            string summary = withinLimit
                                ? $"Solvable in {nextDepth} move(s) (maxMoves={data.maxMoves})."
                                : $"Requires {nextDepth} move(s), exceeds maxMoves={data.maxMoves}.";
                            return new SolverResult(withinLimit, nextDepth, false, summary);
                        }

                        string key = Canonicalize(next, sortBuffer, sb);
                        if (visited.Add(key))
                        {
                            if (visited.Count >= MaxVisitedStates)
                            {
                                return new SolverResult(false, -1, true, $"State limit ({MaxVisitedStates}) reached after exploring {expanded} states.");
                            }

                            queue.Enqueue((next, nextDepth));
                        }
                    }
                }
            }

            return new SolverResult(false, -1, false, $"Unsolvable after exploring {expanded} states.");
        }

        private static int[][] ApplyMove(int[][] state, int from, int to)
        {
            int[][] next = (int[][])state.Clone();
            int[] src = state[from];
            int[] dst = state[to];

            int[] newSrc = new int[src.Length - 1];
            Array.Copy(src, newSrc, newSrc.Length);

            int[] newDst = new int[dst.Length + 1];
            Array.Copy(dst, newDst, dst.Length);
            newDst[dst.Length] = src[src.Length - 1];

            next[from] = newSrc;
            next[to] = newDst;
            return next;
        }

        private static bool IsSolved(int[][] state, int capacity)
        {
            bool hasBlock = false;
            for (int i = 0; i < state.Length; i++)
            {
                int[] stack = state[i];
                if (stack.Length == 0)
                {
                    continue;
                }

                hasBlock = true;
                if (!IsUniformFull(stack, capacity))
                {
                    return false;
                }
            }

            return hasBlock;
        }

        private static bool IsUniform(int[] stack)
        {
            int color = stack[0];
            for (int i = 1; i < stack.Length; i++)
            {
                if (stack[i] != color)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsUniformFull(int[] stack, int capacity)
        {
            return stack.Length == capacity && IsUniform(stack);
        }

        private static string Canonicalize(int[][] state, string[] buffer, StringBuilder sb)
        {
            for (int i = 0; i < state.Length; i++)
            {
                sb.Clear();
                int[] stack = state[i];
                for (int j = 0; j < stack.Length; j++)
                {
                    if (j > 0)
                    {
                        sb.Append(',');
                    }

                    sb.Append(stack[j]);
                }

                buffer[i] = sb.ToString();
            }

            Array.Sort(buffer, StringComparer.Ordinal);
            sb.Clear();
            for (int i = 0; i < buffer.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append('|');
                }

                sb.Append(buffer[i]);
            }

            return sb.ToString();
        }
    }
}
