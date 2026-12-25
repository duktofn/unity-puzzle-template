using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.GameEditor
{
    public static class BatchSolverRunner
    {
        public static async UniTask<BatchSolverReport> RunAsync(
            ILevelSolver solver,
            IReadOnlyList<LevelDocument> documents,
            TimeSpan perLevelTimeout,
            CancellationToken ct,
            Action<int, int, LevelDocument, SolverResult> onProgress = null)
        {
            Dictionary<string, SolverResult> results = new Dictionary<string, SolverResult>(StringComparer.Ordinal);
            int solvable = 0;
            int unsolvable = 0;
            int timedOut = 0;

            for (int i = 0; i < documents.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                LevelDocument doc = documents[i];
                string levelId = doc.Descriptor != null && !string.IsNullOrEmpty(doc.Descriptor.id)
                    ? doc.Descriptor.id
                    : $"level_{i + 1:000}";

                SolverResult result;
                using (CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    if (perLevelTimeout > TimeSpan.Zero)
                    {
                        linkedCts.CancelAfter(perLevelTimeout);
                    }

                    try
                    {
                        result = await solver.SolveAsync(doc.PayloadJson ?? string.Empty, perLevelTimeout, linkedCts.Token);
                    }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    {
                        result = new SolverResult(false, -1, true, "Timed out.");
                    }
                }

                if (result.TimedOut)
                {
                    timedOut++;
                }
                else if (result.IsSolvable)
                {
                    solvable++;
                }
                else
                {
                    unsolvable++;
                }

                results[levelId] = result;
                onProgress?.Invoke(i + 1, documents.Count, doc, result);
            }

            return new BatchSolverReport(documents.Count, solvable, unsolvable, timedOut, results);
        }
    }
}
