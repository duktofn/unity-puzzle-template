using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;

namespace PuzzleKit.Demo2D
{
    public sealed class Demo2DGameplayFactory : IGameplayFactory
    {
        private readonly Demo2DBoardView _boardView;

        public Demo2DGameplayFactory(Demo2DBoardView boardView = null)
        {
            _boardView = boardView;
        }

        public UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor descriptor, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult<ILevelSession>(new Demo2DLevelSession(_boardView));
        }
    }
}
