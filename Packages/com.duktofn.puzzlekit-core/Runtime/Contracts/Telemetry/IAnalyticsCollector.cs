using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public interface IAnalyticsCollector
    {
        void Track(string eventName, IReadOnlyDictionary<string, object> parameters);
    }
}
