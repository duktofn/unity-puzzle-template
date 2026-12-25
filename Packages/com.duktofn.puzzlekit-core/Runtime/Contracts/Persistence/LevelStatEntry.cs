using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class LevelStatEntry
    {
        public int attempts;
        public int fails;
        public int wins;
        public float bestDurationSeconds;
    }
}
