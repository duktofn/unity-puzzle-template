using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IRemoteConfigService
    {
        bool IsFetched { get; }
        UniTask<bool> FetchAsync(CancellationToken ct);
        bool TryGetOverride<T>(string key, out T value);
    }
}
