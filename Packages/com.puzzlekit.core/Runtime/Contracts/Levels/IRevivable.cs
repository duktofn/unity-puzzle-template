using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IRevivable
    {
        bool CanRevive { get; }
        UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct);
    }
}
