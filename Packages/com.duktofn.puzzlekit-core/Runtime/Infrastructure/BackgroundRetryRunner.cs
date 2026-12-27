using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class BackgroundRetryRunner : IDisposable
    {
        private readonly int _maxAttempts;
        private readonly float _baseDelaySeconds;
        private readonly Func<float, CancellationToken, UniTask> _delayProvider;
        private readonly Dictionary<string, Func<CancellationToken, UniTask<bool>>> _pending =
            new Dictionary<string, Func<CancellationToken, UniTask<bool>>>(StringComparer.Ordinal);
        private readonly HashSet<string> _inFlightKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();
        private bool _isDisposed;

        public BackgroundRetryRunner(
            int maxAttempts = 3,
            float baseDelaySeconds = 5f,
            Func<float, CancellationToken, UniTask> delayProvider = null)
        {
            _maxAttempts = Math.Max(1, maxAttempts);
            _baseDelaySeconds = Math.Max(0f, baseDelaySeconds);
            _delayProvider = delayProvider ?? DefaultDelayAsync;
        }

        public int PendingCount => _pending.Count;
        public event Action<string> OperationSucceeded;

        public void RegisterFailed(string key, Func<CancellationToken, UniTask<bool>> operation)
        {
            if (_isDisposed || string.IsNullOrEmpty(key) || operation == null)
            {
                return;
            }

            _pending[key] = operation;
        }

        public bool IsPending(string key)
        {
            return !string.IsNullOrEmpty(key) && _pending.ContainsKey(key);
        }

        public async UniTask RunPendingAsync(CancellationToken ct)
        {
            if (_isDisposed || _pending.Count == 0)
            {
                return;
            }

            ct.ThrowIfCancellationRequested();

            var snapshot = new List<KeyValuePair<string, Func<CancellationToken, UniTask<bool>>>>();
            foreach (KeyValuePair<string, Func<CancellationToken, UniTask<bool>>> pair in _pending)
            {
                if (_inFlightKeys.Add(pair.Key))
                {
                    snapshot.Add(pair);
                }
            }

            if (snapshot.Count == 0)
            {
                return;
            }

            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, _disposeCts.Token);
            var tasks = new UniTask[snapshot.Count];

            for (int i = 0; i < snapshot.Count; i++)
            {
                tasks[i] = RetryOperationAsync(snapshot[i].Key, snapshot[i].Value, linkedCts.Token, ct);
            }

            await UniTask.WhenAll(tasks);
            ct.ThrowIfCancellationRequested();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _disposeCts.Cancel();
            _disposeCts.Dispose();
            _pending.Clear();
            _inFlightKeys.Clear();
        }

        private async UniTask RetryOperationAsync(
            string key,
            Func<CancellationToken, UniTask<bool>> operation,
            CancellationToken linkedCt,
            CancellationToken externalCt)
        {
            try
            {
                for (int attempt = 1; attempt <= _maxAttempts; attempt++)
                {
                    try
                    {
                        await _delayProvider(_baseDelaySeconds * attempt, linkedCt);
                    }
                    catch (OperationCanceledException) when (!externalCt.IsCancellationRequested)
                    {
                        return;
                    }

                    bool succeeded;
                    try
                    {
                        succeeded = await operation(linkedCt);
                    }
                    catch (OperationCanceledException) when (!externalCt.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception)
                    {
                        succeeded = false;
                    }

                    if (succeeded)
                    {
                        if (_pending.TryGetValue(key, out Func<CancellationToken, UniTask<bool>> current) &&
                            ReferenceEquals(current, operation))
                        {
                            _pending.Remove(key);
                        }

                        OperationSucceeded?.Invoke(key);
                        return;
                    }
                }
            }
            finally
            {
                _inFlightKeys.Remove(key);
            }
        }

        private static UniTask DefaultDelayAsync(float seconds, CancellationToken ct)
        {
            return seconds <= 0f
                ? UniTask.CompletedTask
                : UniTask.Delay(TimeSpan.FromSeconds(seconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, ct);
        }
    }
}
