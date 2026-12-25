using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IAuthService
    {
        bool IsSignedIn { get; }
        string UserId { get; }
        UniTask<bool> SignInAsync(CancellationToken ct);
        UniTask SignOutAsync(CancellationToken ct);
    }
}
