using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class TimeSyncBootTask : IBootTask
    {
        public const string RetryKey = "time_sync";

        private readonly ITimeService _timeService;
        private readonly BackgroundRetryRunner _retryRunner;

        public TimeSyncBootTask(ITimeService timeService, BackgroundRetryRunner retryRunner = null)
        {
            _timeService = timeService;
            _retryRunner = retryRunner;
        }

        public BootStage Stage => BootStage.NetworkAndSdk;
        public int Order => 10;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            bool synced = false;
            try
            {
                synced = await _timeService.SyncAsync(ct);
            }
            finally
            {
                if (!synced)
                {
                    _retryRunner?.RegisterFailed(RetryKey, _timeService.SyncAsync);
                }
            }
        }
    }
}
