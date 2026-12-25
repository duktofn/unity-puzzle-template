using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class LevelDescriptor
    {
        public string id;
        public int index;
        public int difficulty;
        public string hash;
        public string file;
    }
}
