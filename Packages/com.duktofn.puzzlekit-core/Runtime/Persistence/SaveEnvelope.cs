using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class SaveEnvelope
    {
        public int schemaVersion = 1;
        public string checksum;
        public string payload;
        public bool obfuscated;
    }
}
