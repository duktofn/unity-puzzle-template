using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ILevelSession : IAsyncDisposable
    {
        event Action<LevelOutcome> Completed;
        UniTask LoadAsync(LevelContext context, CancellationToken ct);
        void StartLevel();
        void Pause();
        void Resume();
        UniTask RestartAsync(CancellationToken ct);
    }
}
