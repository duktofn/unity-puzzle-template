using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class NoOpAuthService : IAuthService
    {
        public bool IsSignedIn => false;
        public string UserId => string.Empty;

        public UniTask<bool> SignInAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult(false);
        }

        public UniTask SignOutAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }
    }
}
