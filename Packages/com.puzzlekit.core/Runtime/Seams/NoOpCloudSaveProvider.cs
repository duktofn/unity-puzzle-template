using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class NoOpCloudSaveProvider : ICloudSaveProvider
    {
        public bool IsAvailable => false;

        public UniTask<string> DownloadAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult<string>(null);
        }

        public UniTask<bool> UploadAsync(string payload, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult(false);
        }
    }
}
