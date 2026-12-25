namespace PuzzleKit.Core
{
    public readonly struct LevelContext
    {
        public LevelDescriptor Descriptor { get; }
        public string LevelJson { get; }
        public int AttemptNumber { get; }

        public LevelContext(LevelDescriptor descriptor, string levelJson, int attemptNumber)
        {
            Descriptor = descriptor;
            LevelJson = levelJson;
            AttemptNumber = attemptNumber;
        }
    }
}
