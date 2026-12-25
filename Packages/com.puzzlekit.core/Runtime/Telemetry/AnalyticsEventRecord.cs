using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public readonly struct AnalyticsEventRecord
    {
        public DateTime TimestampUtc { get; }
        public string EventName { get; }
        public IReadOnlyDictionary<string, object> Parameters { get; }

        public AnalyticsEventRecord(DateTime timestampUtc, string eventName, IReadOnlyDictionary<string, object> parameters)
        {
            TimestampUtc = timestampUtc;
            EventName = eventName;
            Parameters = parameters;
        }
    }
}
