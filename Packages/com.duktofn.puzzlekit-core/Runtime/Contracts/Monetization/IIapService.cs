using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface IIapService
    {
        bool IsInitialized { get; }
        UniTask InitializeAsync(CancellationToken ct);
        ProductInfo GetProduct(string productId);
        UniTask<PurchaseResult> PurchaseAsync(string productId, CancellationToken ct);
        UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct);
        bool HasEntitlement(string productId);
    }
}
