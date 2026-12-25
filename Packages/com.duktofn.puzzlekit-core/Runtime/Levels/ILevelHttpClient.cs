using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ILevelHttpClient
    {
        UniTask<string> GetTextAsync(string url, float timeoutSeconds, CancellationToken ct);
    }
}
