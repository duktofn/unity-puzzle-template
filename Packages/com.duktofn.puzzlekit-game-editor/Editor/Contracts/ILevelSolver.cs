using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.GameEditor
{
    public interface ILevelSolver
    {
        string SolverName { get; }
        UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct);
    }
}
