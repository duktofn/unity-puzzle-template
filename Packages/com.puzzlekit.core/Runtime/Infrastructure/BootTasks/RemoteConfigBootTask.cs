using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class RemoteConfigBootTask : IBootTask
    {
        public const string RetryKey = "remote_config";

        private readonly IRemoteConfigService _remoteConfigService;
        private readonly BackgroundRetryRunner _retryRunner;

        public RemoteConfigBootTask(IRemoteConfigService remoteConfigService, BackgroundRetryRunner retryRunner = null)
        {
            _remoteConfigService = remoteConfigService;
            _retryRunner = retryRunner;
        }

        public BootStage Stage => BootStage.NetworkAndSdk;
        public int Order => 20;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            bool fetched = false;
            try
            {
                fetched = await _remoteConfigService.FetchAsync(ct);
            }
            finally
            {
                if (!fetched)
                {
                    _retryRunner?.RegisterFailed(RetryKey, _remoteConfigService.FetchAsync);
                }
            }
        }
    }
}
