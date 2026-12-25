using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;

namespace PuzzleKit.Demo3D
{
    public sealed class Demo3DGameplayFactory : IGameplayFactory
    {
        private readonly Demo3DBoardView _boardView;

        public Demo3DGameplayFactory(Demo3DBoardView boardView = null)
        {
            _boardView = boardView;
        }

        public UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor descriptor, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult<ILevelSession>(new Demo3DLevelSession(_boardView));
        }
    }
}
