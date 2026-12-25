using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public readonly struct LevelOutcome
    {
        public bool IsWin { get; }
        public int Moves { get; }
        public float DurationSeconds { get; }
        public IReadOnlyDictionary<string, int> BoostersUsed { get; }

        public LevelOutcome(bool isWin, int moves, float durationSeconds, IReadOnlyDictionary<string, int> boostersUsed = null)
        {
            IsWin = isWin;
            Moves = moves;
            DurationSeconds = durationSeconds;
            BoostersUsed = boostersUsed;
        }
    }
}
