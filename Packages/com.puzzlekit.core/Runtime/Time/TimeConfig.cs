using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "TimeConfig", menuName = "PuzzleKit/Core/Time Config")]
    public sealed class TimeConfig : ScriptableObject
    {
        [SerializeField] private string[] _endpoints =
        {
            "https://www.google.com/generate_204",
            "https://cloudflare.com/cdn-cgi/trace"
        };

        [SerializeField] private float _requestTimeoutSeconds = 4f;
        [SerializeField] private int _resetHourOffsetUtc;

        public IReadOnlyList<string> Endpoints => _endpoints;
        public float RequestTimeoutSeconds => _requestTimeoutSeconds;
        public int ResetHourOffsetUtc => _resetHourOffsetUtc;

        private void OnValidate()
        {
            _requestTimeoutSeconds = Mathf.Max(0.5f, _requestTimeoutSeconds);
            _resetHourOffsetUtc = Mathf.Clamp(_resetHourOffsetUtc, -12, 14);
        }
    }
}
