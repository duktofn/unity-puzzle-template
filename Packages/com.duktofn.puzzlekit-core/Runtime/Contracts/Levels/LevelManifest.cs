using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class LevelManifest
    {
        public int schemaVersion = 1;
        public string minClientVersion = "0.1.0";
        public int contentVersion = 1;
        public string updatedUtc;
        public EndOfLevelsMode endOfLevelsMode = EndOfLevelsMode.LoopFromLevel;
        public int loopFromIndex;
        public List<LevelDescriptor> levels = new List<LevelDescriptor>();
    }
}
