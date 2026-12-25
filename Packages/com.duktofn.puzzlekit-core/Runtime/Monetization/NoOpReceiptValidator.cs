using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class NoOpReceiptValidator : IReceiptValidator
    {
        public UniTask<bool> ValidateAsync(string productId, string transactionId, string receipt, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return UniTask.FromResult(true);
        }
    }
}
