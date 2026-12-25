using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ICloudSaveProvider
    {
        bool IsAvailable { get; }
        UniTask<string> DownloadAsync(CancellationToken ct);
        UniTask<bool> UploadAsync(string payload, CancellationToken ct);
    }
}
