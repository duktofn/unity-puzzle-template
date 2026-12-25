using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ITimeService
    {
        bool IsTimeVerified { get; }
        DateTime UtcNow { get; }
        TimeSpan DebugOffset { get; set; }
        UniTask<bool> SyncAsync(CancellationToken ct);
    }
}
