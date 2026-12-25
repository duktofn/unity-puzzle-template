using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IGameplayFactory
    {
        UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor descriptor, CancellationToken ct);
    }
}
