using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.GameEditor;
using UnityEngine;

namespace PuzzleKit.Demo2D.Editor
{
    public sealed class Demo2DLevelSolver : ILevelSolver
    {
        public string SolverName => "Demo2D Lights-Out GF(2)";

        public UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            LightsOutLevelData data;
            try
            {
                data = JsonUtility.FromJson<LightsOutLevelData>(levelJson);
            }
            catch (Exception ex)
            {
                return UniTask.FromResult(new SolverResult(false, -1, false, $"Invalid JSON: {ex.Message}"));
            }

            if (data == null || data.width <= 0 || data.height <= 0 || data.cells == null || data.cells.Length != data.width * data.height)
            {
                return UniTask.FromResult(new SolverResult(false, -1, false, "Invalid Lights-Out level dimensions or cells."));
            }

            int cellCount = data.width * data.height;
            if (cellCount > 25)
            {
                return UniTask.FromResult(new SolverResult(false, -1, false, "Grid exceeds 5x5 bitmask solver limit."));
            }

            LightsOutBoardLogic board = new LightsOutBoardLogic(data);
            if (board.IsWon)
            {
                return UniTask.FromResult(new SolverResult(true, 0, false, "Already solved (0 moves)."));
            }

            if (!board.TrySolveMinMoves(out uint _, out int minMoves))
            {
                return UniTask.FromResult(new SolverResult(false, -1, false, "Unsolvable Lights-Out configuration."));
            }

            bool withinLimit = minMoves <= data.maxMoves;
            string summary = withinLimit
                ? $"Solvable in {minMoves} move(s) (maxMoves={data.maxMoves})."
                : $"Requires {minMoves} move(s), exceeds maxMoves={data.maxMoves}.";
            return UniTask.FromResult(new SolverResult(withinLimit, minMoves, false, summary));
        }
    }
}
