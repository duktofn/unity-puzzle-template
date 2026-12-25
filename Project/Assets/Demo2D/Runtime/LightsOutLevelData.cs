using System;

namespace PuzzleKit.Demo2D
{
    [Serializable]
    public sealed class LightsOutLevelData
    {
        public int width = 3;
        public int height = 3;
        public int maxMoves = 5;
        public int[] cells;
    }
}
