using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public interface IAnalyticsService
    {
        void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null);
        void RegisterCollector(IAnalyticsCollector collector);
        void UnregisterCollector(IAnalyticsCollector collector);
    }
}
