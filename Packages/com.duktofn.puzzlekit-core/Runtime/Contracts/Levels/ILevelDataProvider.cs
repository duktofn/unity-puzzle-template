using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ILevelDataProvider
    {
        UniTask<LevelManifest> GetManifestAsync(CancellationToken ct);
        UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct);
    }
}
