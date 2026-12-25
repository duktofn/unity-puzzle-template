using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IBootTask
    {
        BootStage Stage { get; }
        int Order { get; }
        UniTask ExecuteAsync(CancellationToken ct);
    }
}
