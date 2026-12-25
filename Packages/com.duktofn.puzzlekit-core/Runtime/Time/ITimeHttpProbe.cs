using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ITimeHttpProbe
    {
        UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct);
    }
}
