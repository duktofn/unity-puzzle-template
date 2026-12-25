using System.Collections.Generic;

namespace PuzzleKit.GameEditor
{
    public sealed class BatchSolverReport
    {
        public int TotalCount { get; }
        public int SolvableCount { get; }
        public int UnsolvableCount { get; }
        public int TimedOutCount { get; }
        public IReadOnlyDictionary<string, SolverResult> ResultsByLevelId { get; }

        public BatchSolverReport(
            int totalCount,
            int solvableCount,
            int unsolvableCount,
            int timedOutCount,
            IReadOnlyDictionary<string, SolverResult> resultsByLevelId)
        {
            TotalCount = totalCount;
            SolvableCount = solvableCount;
            UnsolvableCount = unsolvableCount;
            TimedOutCount = timedOutCount;
            ResultsByLevelId = resultsByLevelId;
        }
    }
}
