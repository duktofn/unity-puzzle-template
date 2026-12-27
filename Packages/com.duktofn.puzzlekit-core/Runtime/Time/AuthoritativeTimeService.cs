using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class AuthoritativeTimeService : ITimeService
    {
        private readonly TimeConfig _config;
        private readonly ITimeHttpProbe _probe;
        private readonly IMonotonicClock _clock;

        private DateTime _syncedServerUtc;
        private double _syncedMonotonicSeconds;
        private double _highestMonotonicSeconds;
        private int _syncVersion;

        public bool IsTimeVerified { get; private set; }
        public TimeSpan DebugOffset { get; set; }

        public DateTime UtcNow
        {
            get
            {
                if (!IsTimeVerified)
                {
                    return DateTime.UtcNow + DebugOffset;
                }

                var currentMonotonic = _clock.RealtimeSinceStartupSeconds;
                if (currentMonotonic > _highestMonotonicSeconds)
                {
                    _highestMonotonicSeconds = currentMonotonic;
                }

                var elapsedSeconds = _highestMonotonicSeconds - _syncedMonotonicSeconds;
                return _syncedServerUtc.AddSeconds(elapsedSeconds) + DebugOffset;
            }
        }

        public AuthoritativeTimeService(TimeConfig config, ITimeHttpProbe probe, IMonotonicClock clock)
        {
            _config = config;
            _probe = probe;
            _clock = clock;
        }

        public async UniTask<bool> SyncAsync(CancellationToken ct)
        {
            int version = ++_syncVersion;
            if (_config == null || _config.Endpoints == null)
            {
                if (_syncVersion == version)
                {
                    IsTimeVerified = false;
                }

                return false;
            }

            var endpoints = _config.Endpoints;
            for (var i = 0; i < endpoints.Count; i++)
            {
                var endpoint = endpoints[i];
                if (string.IsNullOrWhiteSpace(endpoint))
                {
                    continue;
                }

                DateTime? serverUtc;
                try
                {
                    serverUtc = await _probe.FetchUtcAsync(endpoint, _config.RequestTimeoutSeconds, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception)
                {
                    continue;
                }

                if (!serverUtc.HasValue)
                {
                    continue;
                }

                if (_syncVersion == version)
                {
                    _syncedServerUtc = DateTime.SpecifyKind(serverUtc.Value, DateTimeKind.Utc);
                    _syncedMonotonicSeconds = _clock.RealtimeSinceStartupSeconds;
                    _highestMonotonicSeconds = _syncedMonotonicSeconds;
                    IsTimeVerified = true;
                    return true;
                }

                return false;
            }

            if (_syncVersion == version)
            {
                IsTimeVerified = false;
            }

            return false;
        }
    }
}
