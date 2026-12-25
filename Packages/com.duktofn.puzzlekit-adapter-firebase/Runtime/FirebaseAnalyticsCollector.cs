#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_ANALYTICS
using System.Collections.Generic;
using Firebase.Analytics;
using PuzzleKit.Core;

namespace PuzzleKit.Adapters.Firebase
{
    public sealed class FirebaseAnalyticsCollector : IAnalyticsCollector
    {
        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return;
            }

            if (parameters == null || parameters.Count == 0)
            {
                FirebaseAnalytics.LogEvent(eventName);
                return;
            }

            var converted = new List<Parameter>(parameters.Count);
            foreach (KeyValuePair<string, object> pair in parameters)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null)
                {
                    continue;
                }

                switch (pair.Value)
                {
                    case string s:
                        converted.Add(new Parameter(pair.Key, s));
                        break;
                    case long l:
                        converted.Add(new Parameter(pair.Key, l));
                        break;
                    case int i:
                        converted.Add(new Parameter(pair.Key, i));
                        break;
                    case double d:
                        converted.Add(new Parameter(pair.Key, d));
                        break;
                    case float f:
                        converted.Add(new Parameter(pair.Key, (double)f));
                        break;
                    case bool b:
                        converted.Add(new Parameter(pair.Key, b ? 1L : 0L));
                        break;
                    default:
                        converted.Add(new Parameter(pair.Key, pair.Value.ToString()));
                        break;
                }
            }

            FirebaseAnalytics.LogEvent(eventName, converted.ToArray());
        }
    }
}
#endif
