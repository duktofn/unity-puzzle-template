using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IReceiptValidator
    {
        UniTask<bool> ValidateAsync(string productId, string transactionId, string receipt, CancellationToken ct);
    }
}
