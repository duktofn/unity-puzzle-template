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
            List<LevelDocument> snapshot = new List<LevelDocument>(documents);
            Dictionary<string, SolverResult> results = new Dictionary<string, SolverResult>(StringComparer.Ordinal);
            int solvable = 0;
            int unsolvable = 0;
            int timedOut = 0;

            for (int i = 0; i < snapshot.Count; i++)
            {
                ct.ThrowIfCancellationRequested();

                LevelDocument doc = snapshot[i];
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
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (OperationCanceledException)
                    {
                        result = new SolverResult(false, -1, true, "Timed out.");
                    }
                    catch (Exception ex)
                    {
                        result = new SolverResult(false, -1, false, $"Solver error: {ex.Message}");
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
                onProgress?.Invoke(i + 1, snapshot.Count, doc, result);

                if (i + 1 < snapshot.Count)
                {
                    await UniTask.Yield(ct);
                }
            }

            return new BatchSolverReport(snapshot.Count, solvable, unsolvable, timedOut, results);
        }
    }
}
