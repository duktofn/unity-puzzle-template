namespace PuzzleKit.Core
{
    public readonly struct ReviveContext
    {
        public string Source { get; }
        public int ReviveCountInAttempt { get; }

        public ReviveContext(string source, int reviveCountInAttempt)
        {
            Source = source;
            ReviveCountInAttempt = reviveCountInAttempt;
        }
    }
}
