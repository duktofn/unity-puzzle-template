using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class PurchaseProcessor
    {
        private readonly IapConfig _config;
        private readonly IReceiptValidator _receiptValidator;
        private readonly ISaveService _saveService;
        private readonly IEconomyService _economyService;
        private readonly IInventoryService _inventoryService;
        private readonly IMessageBus _messageBus;
        private readonly IAnalyticsService _analytics;

        public PurchaseProcessor(
            IapConfig config,
            IReceiptValidator receiptValidator,
            ISaveService saveService,
            IEconomyService economyService,
            IInventoryService inventoryService,
            IMessageBus messageBus,
            IAnalyticsService analytics)
        {
            _config = config;
            _receiptValidator = receiptValidator;
            _saveService = saveService;
            _economyService = economyService;
            _inventoryService = inventoryService;
            _messageBus = messageBus;
            _analytics = analytics;
        }

        public bool HasEntitlement(string productId)
        {
            return !string.IsNullOrEmpty(productId) &&
                   _saveService.State.entitlements.TryGetValue(productId, out bool owned) &&
                   owned;
        }

        public async UniTask<PurchaseStatus> ProcessPurchaseAsync(
            string productId,
            string transactionId,
            string receipt,
            Func<UniTask> confirmCallback,
            CancellationToken ct)
        {
            if (string.IsNullOrEmpty(productId) || string.IsNullOrEmpty(transactionId))
            {
                return PurchaseStatus.Failed;
            }

            if (_saveService.State.processedTransactionIds.Contains(transactionId))
            {
                if (confirmCallback != null)
                {
                    await confirmCallback();
                }

                return PurchaseStatus.AlreadyOwned;
            }

            bool isValid = await _receiptValidator.ValidateAsync(productId, transactionId, receipt, ct);
            if (!isValid)
            {
                return PurchaseStatus.ValidationFailed;
            }

            IapProductDefinition product = _config.FindProduct(productId);
            if (product == null)
            {
                return PurchaseStatus.Failed;
            }

            string source = $"iap:{productId}";
            for (int i = 0; i < product.grants.Count; i++)
            {
                RewardGrant grant = product.grants[i];
                if (grant.isCurrency)
                {
                    _economyService.Grant(grant.targetId, grant.amount, source);
                }
                else
                {
                    _inventoryService.Add(grant.targetId, grant.amount, source);
                }
            }

            if (!product.isConsumable || product.isRemoveAds)
            {
                _saveService.State.entitlements[productId] = true;
                _messageBus.Publish(new EntitlementChangedMessage(productId, true));
            }

            _saveService.State.processedTransactionIds.Add(transactionId);
            await _saveService.SaveAsync(SaveReason.Transaction, ct);

            if (confirmCallback != null)
            {
                await confirmCallback();
            }

            _analytics.Track(
                "iap_purchase",
                new Dictionary<string, object>
                {
                    { "product_id", productId },
                    { "transaction_id", transactionId }
                });

            return PurchaseStatus.Succeeded;
        }
    }
}
