using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ISceneNavigator
    {
        string CurrentSceneName { get; }
        UniTask LoadSceneAsync(string sceneName, CancellationToken ct);
    }
}
