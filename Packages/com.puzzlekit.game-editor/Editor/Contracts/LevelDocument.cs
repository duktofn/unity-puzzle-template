using PuzzleKit.Core;

namespace PuzzleKit.GameEditor
{
    public sealed class LevelDocument
    {
        public LevelDescriptor Descriptor { get; set; }
        public string PayloadJson { get; set; }
        public string FilePath { get; set; }
        public bool IsDirty { get; set; }
    }
}
