using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class UnityMonotonicClock : IMonotonicClock
    {
        public double RealtimeSinceStartupSeconds => Time.realtimeSinceStartupAsDouble;
    }
}
