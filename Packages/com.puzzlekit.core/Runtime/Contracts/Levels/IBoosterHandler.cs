using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IBoosterHandler
    {
        bool CanUseBooster(string boosterId);
        UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct);
    }
}
