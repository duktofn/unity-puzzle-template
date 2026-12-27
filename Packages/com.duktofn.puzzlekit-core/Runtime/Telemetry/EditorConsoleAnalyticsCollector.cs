using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class EditorConsoleAnalyticsCollector : IAnalyticsCollector
    {
        public void Track(string eventName, IReadOnlyDictionary<string, object> parameters)
        {
#if PUZZLEKIT_DEBUG || DEBUG || UNITY_EDITOR
            if (parameters == null || parameters.Count == 0)
            {
                Debug.Log($"[Analytics] {eventName}");
                return;
            }

            var builder = new StringBuilder(64);
            builder.Append("[Analytics] ").Append(eventName).Append(" { ");
            bool first = true;
            foreach (KeyValuePair<string, object> pair in parameters)
            {
                if (!first)
                {
                    builder.Append(", ");
                }

                builder.Append(pair.Key).Append('=').Append(pair.Value);
                first = false;
            }

            builder.Append(" }");
            Debug.Log(builder.ToString());
#endif
        }
    }
}
