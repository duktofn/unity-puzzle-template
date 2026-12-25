using System;
using System.Collections.Generic;

namespace PuzzleKit.Demo3D
{
    [Serializable]
    public sealed class StackSortLevelData
    {
        public int stackCapacity = 4;
        public int maxMoves = 20;
        public List<StackColumnData> stacks = new List<StackColumnData>();
    }
}
