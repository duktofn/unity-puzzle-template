#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_ANALYTICS
using System;
using System.Collections.Generic;
using Firebase.Analytics;
using PuzzleKit.Core;

namespace PuzzleKit.Adapters.Firebase
{
    public sealed class FirebaseAnalyticsCollector : IAnalyticsCollector, IDisposable
    {
        private const int MaxBufferedEvents = 32;
        private const int MaxNameLength = 40;
        private const int MaxStringValueLength = 100;
        private const int MaxParameters = 25;

        private readonly FirebaseBootstrap _bootstrap;
        private readonly Queue<(string eventName, Dictionary<string, object> parameters)> _pending =
            new Queue<(string, Dictionary<string, object>)>();
        private bool _subscribed;

        public FirebaseAnalyticsCollector(FirebaseBootstrap bootstrap = null)
        {
            _bootstrap = bootstrap;
            if (_bootstrap != null && !_bootstrap.IsReady)
            {
                _bootstrap.Ready += HandleBootstrapReady;
                _subscribed = true;
            }
        }

        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return;
            }

            if (_bootstrap != null && !_bootstrap.IsReady)
            {
                if (_pending.Count >= MaxBufferedEvents)
                {
                    _pending.Dequeue();
                }

                _pending.Enqueue((eventName, CopyParameters(parameters)));
                return;
            }

            SendEvent(eventName, parameters);
        }

        public void Dispose()
        {
            Unsubscribe();
            _pending.Clear();
        }

        private void HandleBootstrapReady()
        {
            Unsubscribe();
            while (_pending.Count > 0)
            {
                (string eventName, Dictionary<string, object> parameters) = _pending.Dequeue();
                SendEvent(eventName, parameters);
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed && _bootstrap != null)
            {
                _bootstrap.Ready -= HandleBootstrapReady;
                _subscribed = false;
            }
        }

        private static Dictionary<string, object> CopyParameters(IReadOnlyDictionary<string, object> source)
        {
            if (source == null || source.Count == 0)
            {
                return null;
            }

            var copy = new Dictionary<string, object>(source.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in source)
            {
                copy[pair.Key] = pair.Value;
            }

            return copy;
        }

        private static void SendEvent(string eventName, IReadOnlyDictionary<string, object> parameters)
        {
            string safeEventName = Clamp(eventName, MaxNameLength);
            if (parameters == null || parameters.Count == 0)
            {
                FirebaseAnalytics.LogEvent(safeEventName);
                return;
            }

            var converted = new List<Parameter>(Math.Min(parameters.Count, MaxParameters));
            foreach (KeyValuePair<string, object> pair in parameters)
            {
                if (converted.Count >= MaxParameters)
                {
                    break;
                }

                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null)
                {
                    continue;
                }

                string safeKey = Clamp(pair.Key, MaxNameLength);
                switch (pair.Value)
                {
                    case string s:
                        converted.Add(new Parameter(safeKey, Clamp(s, MaxStringValueLength)));
                        break;
                    case long l:
                        converted.Add(new Parameter(safeKey, l));
                        break;
                    case int i:
                        converted.Add(new Parameter(safeKey, i));
                        break;
                    case double d:
                        converted.Add(new Parameter(safeKey, d));
                        break;
                    case float f:
                        converted.Add(new Parameter(safeKey, (double)f));
                        break;
                    case bool b:
                        converted.Add(new Parameter(safeKey, b ? 1L : 0L));
                        break;
                    default:
                        converted.Add(new Parameter(safeKey, Clamp(pair.Value.ToString(), MaxStringValueLength)));
                        break;
                }
            }

            if (converted.Count == 0)
            {
                FirebaseAnalytics.LogEvent(safeEventName);
                return;
            }

            FirebaseAnalytics.LogEvent(safeEventName, converted.ToArray());
        }

        private static string Clamp(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            {
                return value ?? string.Empty;
            }

            return value.Substring(0, maxLength);
        }
    }
}
#endif
