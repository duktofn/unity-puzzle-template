using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class FakeIapService : IIapService
    {
        private readonly IapConfig _config;
        private readonly PurchaseProcessor _processor;
        private readonly HashSet<string> _entitlements = new HashSet<string>(StringComparer.Ordinal);

        public bool IsInitialized { get; private set; }
        public PurchaseStatus SimulatedStatus { get; set; } = PurchaseStatus.Succeeded;
        public List<string> SimulatedRestoredIds { get; } = new List<string>();

        public FakeIapService(IapConfig config = null, PurchaseProcessor processor = null)
        {
#if !UNITY_EDITOR && !DEBUG && !PUZZLEKIT_DEBUG && !PUZZLEKIT_ALLOW_FAKE_MONETIZATION
            if (!UnityEngine.Debug.isDebugBuild)
            {
                throw new InvalidOperationException("Fake monetization service cannot be used in Release builds.");
            }
#endif
            _config = config;
            _processor = processor;
        }

        public UniTask InitializeAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        public ProductInfo GetProduct(string productId)
        {
            IapProductDefinition definition = _config != null ? _config.FindProduct(productId) : null;
            if (definition == null)
            {
                return new ProductInfo(productId, string.Empty, 0m, string.Empty, true, false);
            }

            return new ProductInfo(
                definition.productId,
                definition.fallbackLocalizedPrice,
                0m,
                "USD",
                definition.isConsumable,
                true);
        }

        public async UniTask<PurchaseResult> PurchaseAsync(string productId, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (SimulatedStatus != PurchaseStatus.Succeeded)
            {
                return new PurchaseResult(SimulatedStatus, productId, string.Empty, SimulatedStatus.ToString());
            }

            string transactionId = Guid.NewGuid().ToString("N");
            if (_processor != null)
            {
                PurchaseStatus status = await _processor.ProcessPurchaseAsync(
                    productId,
                    transactionId,
                    "fake_receipt",
                    () => UniTask.CompletedTask,
                    ct);
                if (status == PurchaseStatus.Succeeded || status == PurchaseStatus.AlreadyOwned)
                {
                    TrackEntitlementIfNonConsumable(productId);
                }

                return new PurchaseResult(status, productId, transactionId);
            }

            TrackEntitlementIfNonConsumable(productId);
            return new PurchaseResult(PurchaseStatus.Succeeded, productId, transactionId);
        }

        public UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var restored = new List<string>(SimulatedRestoredIds.Count);
            for (int i = 0; i < SimulatedRestoredIds.Count; i++)
            {
                string productId = SimulatedRestoredIds[i];
                if (string.IsNullOrEmpty(productId))
                {
                    continue;
                }

                TrackEntitlementIfNonConsumable(productId);
                _processor?.RestoreEntitlement(productId);
                restored.Add(productId);
            }

            return UniTask.FromResult(new RestoreResult(true, restored));
        }

        public bool HasEntitlement(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return false;
            }

            return _entitlements.Contains(productId) || (_processor != null && _processor.HasEntitlement(productId));
        }

        private void TrackEntitlementIfNonConsumable(string productId)
        {
            IapProductDefinition definition = _config != null ? _config.FindProduct(productId) : null;
            if (definition == null || !definition.isConsumable || definition.isRemoveAds)
            {
                _entitlements.Add(productId);
            }
        }
    }
}
