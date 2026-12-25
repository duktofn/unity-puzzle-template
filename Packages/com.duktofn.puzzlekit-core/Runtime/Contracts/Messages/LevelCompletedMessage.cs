namespace PuzzleKit.Core
{
    public readonly struct LevelCompletedMessage
    {
        public string LevelId { get; }
        public int LevelIndex { get; }
        public LevelOutcome Outcome { get; }
        public int FailCountBefore { get; }

        public LevelCompletedMessage(string levelId, int levelIndex, LevelOutcome outcome, int failCountBefore)
        {
            LevelId = levelId;
            LevelIndex = levelIndex;
            Outcome = outcome;
            FailCountBefore = failCountBefore;
        }
    }
}
