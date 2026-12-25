using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class SessionStartBootTask : IBootTask
    {
        private readonly SessionTracker _sessionTracker;

        public SessionStartBootTask(SessionTracker sessionTracker)
        {
            _sessionTracker = sessionTracker;
        }

        public BootStage Stage => BootStage.LocalCritical;
        public int Order => 20;

        public UniTask ExecuteAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _sessionTracker.StartSession();
            return UniTask.CompletedTask;
        }
    }
}
