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
        private readonly HashSet<string> _inFlightTransactionIds = new HashSet<string>(StringComparer.Ordinal);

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

        public void RestoreEntitlement(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return;
            }

            IapProductDefinition product = _config != null ? _config.FindProduct(productId) : null;
            if (product != null && product.isConsumable && !product.isRemoveAds)
            {
                return;
            }

            if (_saveService.State.entitlements.TryGetValue(productId, out bool owned) && owned)
            {
                return;
            }

            _saveService.State.entitlements[productId] = true;
            _messageBus.Publish(new EntitlementChangedMessage(productId, true));
            _saveService.RequestDebouncedSave(SaveReason.Transaction);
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

            if (!_inFlightTransactionIds.Add(transactionId))
            {
                return PurchaseStatus.Failed;
            }

            try
            {
                if (_saveService.State.processedTransactionIds.Contains(transactionId))
                {
                    if (confirmCallback != null)
                    {
                        try
                        {
                            await confirmCallback();
                        }
                        catch (Exception)
                        {
                        }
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

                Dictionary<string, long> priorCurrencies = null;
                Dictionary<string, int> priorItems = null;
                for (int i = 0; i < product.grants.Count; i++)
                {
                    RewardGrant grant = product.grants[i];
                    if (string.IsNullOrEmpty(grant.targetId))
                    {
                        continue;
                    }

                    if (grant.isCurrency)
                    {
                        priorCurrencies ??= new Dictionary<string, long>(StringComparer.Ordinal);
                        if (!priorCurrencies.ContainsKey(grant.targetId))
                        {
                            priorCurrencies[grant.targetId] = _economyService.GetBalance(grant.targetId);
                        }
                    }
                    else
                    {
                        priorItems ??= new Dictionary<string, int>(StringComparer.Ordinal);
                        if (!priorItems.ContainsKey(grant.targetId))
                        {
                            priorItems[grant.targetId] = _inventoryService.GetCount(grant.targetId);
                        }
                    }
                }

                bool hadEntitlementKey = _saveService.State.entitlements.TryGetValue(productId, out bool prevEntitlement);

                bool grantedEntitlement = false;
                using (_saveService.BeginSaveBatch(autoSaveOnDispose: false))
                {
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
                        grantedEntitlement = true;
                    }

                    _saveService.State.processedTransactionIds.Add(transactionId);
                }

                bool saved;
                try
                {
                    saved = await _saveService.SaveAsync(SaveReason.Transaction, CancellationToken.None);
                }
                catch (Exception)
                {
                    saved = false;
                }

                if (!saved)
                {
                    using (_saveService.BeginSaveBatch(autoSaveOnDispose: false))
                    {
                        if (priorCurrencies != null)
                        {
                            foreach (KeyValuePair<string, long> entry in priorCurrencies)
                            {
                                _economyService.SetBalance(entry.Key, entry.Value, "iap_rollback");
                            }
                        }

                        if (priorItems != null)
                        {
                            foreach (KeyValuePair<string, int> entry in priorItems)
                            {
                                _inventoryService.SetCount(entry.Key, entry.Value, "iap_rollback");
                            }
                        }

                        if (grantedEntitlement)
                        {
                            if (hadEntitlementKey)
                            {
                                _saveService.State.entitlements[productId] = prevEntitlement;
                            }
                            else
                            {
                                _saveService.State.entitlements.Remove(productId);
                            }
                        }

                        _saveService.State.processedTransactionIds.Remove(transactionId);
                    }

                    return PurchaseStatus.Failed;
                }

                if (grantedEntitlement)
                {
                    _messageBus.Publish(new EntitlementChangedMessage(productId, true));
                }

                _analytics.Track(
                    "iap_purchase",
                    new Dictionary<string, object>
                    {
                        { "product_id", productId },
                        { "transaction_id", transactionId }
                    });

                if (confirmCallback != null)
                {
                    try
                    {
                        await confirmCallback();
                    }
                    catch (Exception)
                    {
                    }
                }

                return PurchaseStatus.Succeeded;
            }
            finally
            {
                _inFlightTransactionIds.Remove(transactionId);
            }
        }
    }
}
