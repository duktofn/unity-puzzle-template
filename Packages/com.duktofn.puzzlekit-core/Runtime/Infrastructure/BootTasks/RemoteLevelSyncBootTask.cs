using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class RemoteLevelSyncBootTask : IBootTask
    {
        public const string RetryKey = "remote_level_sync";

        private readonly RemoteLevelSyncService _remoteLevelSyncService;
        private readonly BackgroundRetryRunner _retryRunner;

        public RemoteLevelSyncBootTask(RemoteLevelSyncService remoteLevelSyncService, BackgroundRetryRunner retryRunner = null)
        {
            _remoteLevelSyncService = remoteLevelSyncService;
            _retryRunner = retryRunner;
        }

        public BootStage Stage => BootStage.NetworkAndSdk;
        public int Order => 30;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            bool synced = false;
            try
            {
                synced = await _remoteLevelSyncService.SyncAsync(ct);
            }
            finally
            {
                if (!synced)
                {
                    _retryRunner?.RegisterFailed(RetryKey, _remoteLevelSyncService.SyncAsync);
                }
            }
        }
    }
}
