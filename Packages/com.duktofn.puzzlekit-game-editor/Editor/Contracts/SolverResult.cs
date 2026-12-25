namespace PuzzleKit.GameEditor
{
    public readonly struct SolverResult
    {
        public bool IsSolvable { get; }
        public int MinMoves { get; }
        public bool TimedOut { get; }
        public string Summary { get; }

        public SolverResult(bool isSolvable, int minMoves, bool timedOut, string summary)
        {
            IsSolvable = isSolvable;
            MinMoves = minMoves;
            TimedOut = timedOut;
            Summary = summary;
        }
    }
}
