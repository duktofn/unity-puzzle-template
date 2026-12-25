namespace PuzzleKit.Core
{
    public interface IMonotonicClock
    {
        double RealtimeSinceStartupSeconds { get; }
    }
}
