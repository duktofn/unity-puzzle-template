using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class AnalyticsService : IAnalyticsService
    {
        private readonly List<IAnalyticsCollector> _collectors = new List<IAnalyticsCollector>();
        private readonly List<AnalyticsEventRecord> _recentEvents;
        private readonly int _capacity;

        public IReadOnlyList<AnalyticsEventRecord> RecentEvents => _recentEvents;

        public AnalyticsService(int recentCapacity = 100)
        {
            _capacity = Math.Max(1, recentCapacity);
            _recentEvents = new List<AnalyticsEventRecord>(_capacity);
        }

        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return;
            }

            if (_recentEvents.Count >= _capacity)
            {
                _recentEvents.RemoveAt(0);
            }

            _recentEvents.Add(new AnalyticsEventRecord(DateTime.UtcNow, eventName, parameters));

            for (int i = 0; i < _collectors.Count; i++)
            {
                try
                {
                    _collectors[i].Track(eventName, parameters);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
            }
        }

        public void RegisterCollector(IAnalyticsCollector collector)
        {
            if (collector == null || _collectors.Contains(collector))
            {
                return;
            }

            _collectors.Add(collector);
        }

        public void UnregisterCollector(IAnalyticsCollector collector)
        {
            _collectors.Remove(collector);
        }
    }
}
