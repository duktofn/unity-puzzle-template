using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.GameEditor
{
    public interface ILevelPublisher
    {
        string DisplayName { get; }
        UniTask<PublishResult> PublishAsync(PublishBundle bundle, CancellationToken ct);
    }
}
