using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using UnityEngine.Purchasing;

namespace PuzzleKit.Adapters.UnityIAP
{
    public sealed class UnityIapAdapter : IIapService, IDisposable
    {
        private readonly IapConfig _config;
        private readonly PurchaseProcessor _purchaseProcessor;
        private readonly Dictionary<string, Product> _productsById = new Dictionary<string, Product>(StringComparer.Ordinal);
        private readonly CancellationTokenSource _disposeCts = new CancellationTokenSource();

        private StoreController _store;
        private UniTaskCompletionSource<bool> _productsFetchedTcs;
        private UniTaskCompletionSource<Orders> _purchasesFetchedTcs;
        private UniTaskCompletionSource<PurchaseResult> _pendingPurchaseTcs;
        private string _pendingPurchaseProductId;
        private bool _isInitialized;
        private bool _disposed;

        public bool IsInitialized => _isInitialized;

        public UnityIapAdapter(IapConfig config, PurchaseProcessor purchaseProcessor)
        {
            _config = config;
            _purchaseProcessor = purchaseProcessor;
        }

        public async UniTask InitializeAsync(CancellationToken ct)
        {
            if (_isInitialized || _disposed)
            {
                return;
            }

            _store = UnityIAPServices.StoreController();
            SubscribeStoreEvents();

            await _store.Connect().AsUniTask().AttachExternalCancellation(ct);

            List<ProductDefinition> definitions = BuildProductDefinitions();
            _productsFetchedTcs = new UniTaskCompletionSource<bool>();
            _store.FetchProducts(definitions);
            bool productsLoaded = await _productsFetchedTcs.Task.AttachExternalCancellation(ct);
            _productsFetchedTcs = null;

            if (!productsLoaded)
            {
                return;
            }

            _purchasesFetchedTcs = new UniTaskCompletionSource<Orders>();
            _store.FetchPurchases();
            Orders initialOrders = await _purchasesFetchedTcs.Task.AttachExternalCancellation(ct);
            _purchasesFetchedTcs = null;

            if (initialOrders != null)
            {
                await ProcessOrdersAsync(initialOrders, ct);
            }

            _isInitialized = true;
        }

        public ProductInfo GetProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return default;
            }

            if (_productsById.TryGetValue(productId, out Product product))
            {
                return new ProductInfo(
                    product.definition.id,
                    product.metadata.localizedPriceString,
                    product.metadata.localizedPrice,
                    product.metadata.isoCurrencyCode,
                    product.definition.type == ProductType.Consumable,
                    product.availableToPurchase);
            }

            IapProductDefinition fallback = _config.FindProduct(productId);
            if (fallback == null)
            {
                return default;
            }

            return new ProductInfo(
                fallback.productId,
                fallback.fallbackLocalizedPrice,
                0m,
                string.Empty,
                fallback.isConsumable,
                false);
        }

        public async UniTask<PurchaseResult> PurchaseAsync(string productId, CancellationToken ct)
        {
            if (!_isInitialized)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Store not initialized");
            }

            if (!_productsById.TryGetValue(productId, out Product product) || !product.availableToPurchase)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Product unavailable");
            }

            if (_pendingPurchaseTcs != null)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Purchase already in progress");
            }

            _pendingPurchaseProductId = productId;
            _pendingPurchaseTcs = new UniTaskCompletionSource<PurchaseResult>();

            using (ct.Register(() =>
                   {
                       _pendingPurchaseTcs?.TrySetResult(
                           new PurchaseResult(PurchaseStatus.Canceled, productId, null, "Canceled"));
                   }))
            {
                _store.PurchaseProduct(product);
                PurchaseResult result = await _pendingPurchaseTcs.Task;
                _pendingPurchaseTcs = null;
                _pendingPurchaseProductId = null;
                return result;
            }
        }

        public async UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct)
        {
            if (!_isInitialized)
            {
                return new RestoreResult(false, Array.Empty<string>(), "Store not initialized");
            }

            var restoreCallTcs = new UniTaskCompletionSource<(bool success, string error)>();
            _purchasesFetchedTcs = new UniTaskCompletionSource<Orders>();

            _store.RestoreTransactions((success, error) =>
            {
                restoreCallTcs.TrySetResult((success, error));
            });

            (bool success, string error) restoreStatus = await restoreCallTcs.Task.AttachExternalCancellation(ct);
            if (!restoreStatus.success)
            {
                _purchasesFetchedTcs?.TrySetResult(null);
                _purchasesFetchedTcs = null;
                return new RestoreResult(false, Array.Empty<string>(), restoreStatus.error);
            }

            Orders orders = await _purchasesFetchedTcs.Task.AttachExternalCancellation(ct);
            _purchasesFetchedTcs = null;

            List<string> restoredIds = orders != null
                ? await ProcessOrdersAsync(orders, ct)
                : new List<string>();

            return new RestoreResult(true, restoredIds);
        }

        public bool HasEntitlement(string productId)
        {
            return _purchaseProcessor.HasEntitlement(productId);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _disposeCts.Cancel();
            _disposeCts.Dispose();

            if (_store != null)
            {
                UnsubscribeStoreEvents();
                _store = null;
            }

            _productsFetchedTcs?.TrySetResult(false);
            _purchasesFetchedTcs?.TrySetResult(null);
            _pendingPurchaseTcs?.TrySetResult(
                new PurchaseResult(PurchaseStatus.Canceled, _pendingPurchaseProductId, null, "Disposed"));
        }

        private void SubscribeStoreEvents()
        {
            _store.OnStoreConnected += HandleStoreConnected;
            _store.OnStoreDisconnected += HandleStoreDisconnected;
            _store.OnProductsFetched += HandleProductsFetched;
            _store.OnProductsFetchFailed += HandleProductsFetchFailed;
            _store.OnPurchasesFetched += HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            _store.OnPurchasePending += HandlePurchasePending;
            _store.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            _store.OnPurchaseFailed += HandlePurchaseFailed;
            _store.OnPurchaseDeferred += HandlePurchaseDeferred;
        }

        private void UnsubscribeStoreEvents()
        {
            _store.OnStoreConnected -= HandleStoreConnected;
            _store.OnStoreDisconnected -= HandleStoreDisconnected;
            _store.OnProductsFetched -= HandleProductsFetched;
            _store.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _store.OnPurchasesFetched -= HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            _store.OnPurchasePending -= HandlePurchasePending;
            _store.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _store.OnPurchaseFailed -= HandlePurchaseFailed;
            _store.OnPurchaseDeferred -= HandlePurchaseDeferred;
        }

        private List<ProductDefinition> BuildProductDefinitions()
        {
            var definitions = new List<ProductDefinition>(_config.products.Count);
            for (int i = 0; i < _config.products.Count; i++)
            {
                IapProductDefinition entry = _config.products[i];
                ProductType productType = entry.isConsumable ? ProductType.Consumable : ProductType.NonConsumable;
                string storeSpecificId = ResolveStoreSpecificId(entry);
                definitions.Add(new ProductDefinition(entry.productId, storeSpecificId, productType));
            }

            return definitions;
        }

        private static string ResolveStoreSpecificId(IapProductDefinition entry)
        {
#if UNITY_IOS
            return string.IsNullOrEmpty(entry.storeIdApple) ? entry.productId : entry.storeIdApple;
#elif UNITY_ANDROID
            return string.IsNullOrEmpty(entry.storeIdGoogle) ? entry.productId : entry.storeIdGoogle;
#else
            return entry.productId;
#endif
        }

        private void HandleStoreConnected()
        {
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription description)
        {
            _isInitialized = false;
            _productsFetchedTcs?.TrySetResult(false);
            _purchasesFetchedTcs?.TrySetResult(null);
        }

        private void HandleProductsFetched(List<Product> products)
        {
            _productsById.Clear();
            if (products != null)
            {
                for (int i = 0; i < products.Count; i++)
                {
                    Product product = products[i];
                    _productsById[product.definition.id] = product;
                }
            }

            _productsFetchedTcs?.TrySetResult(true);
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            _productsFetchedTcs?.TrySetResult(false);
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            if (_purchasesFetchedTcs != null)
            {
                _purchasesFetchedTcs.TrySetResult(orders);
                return;
            }

            if (orders != null && !_disposed)
            {
                ProcessOrdersAsync(orders, _disposeCts.Token).Forget();
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            _purchasesFetchedTcs?.TrySetResult(null);
        }

        private void HandlePurchasePending(PendingOrder order)
        {
            ProcessPendingOrderAsync(order, _disposeCts.Token).Forget();
        }

        private async UniTaskVoid ProcessPendingOrderAsync(PendingOrder order, CancellationToken ct)
        {
            string productId = ExtractProductId(order);
            string transactionId = order.Info?.TransactionID;
            string receipt = ExtractReceipt(order);

            PurchaseStatus status = await _purchaseProcessor.ProcessPurchaseAsync(
                productId,
                transactionId,
                receipt,
                () =>
                {
                    _store?.ConfirmPurchase(order);
                    return UniTask.CompletedTask;
                },
                ct);

            if (status != PurchaseStatus.Succeeded && status != PurchaseStatus.AlreadyOwned)
            {
                TryCompletePendingPurchase(productId, new PurchaseResult(status, productId, transactionId));
            }
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            switch (order)
            {
                case ConfirmedOrder confirmedOrder:
                {
                    string productId = ExtractProductId(confirmedOrder);
                    TryCompletePendingPurchase(
                        productId,
                        new PurchaseResult(PurchaseStatus.Succeeded, productId, confirmedOrder.Info?.TransactionID));
                    break;
                }
                case FailedOrder failedOrder:
                {
                    string productId = ExtractProductId(failedOrder);
                    TryCompletePendingPurchase(
                        productId,
                        new PurchaseResult(
                            PurchaseStatus.Failed,
                            productId,
                            null,
                            $"{failedOrder.FailureReason}: {failedOrder.Details}"));
                    break;
                }
            }
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            string productId = ExtractProductId(failedOrder);
            PurchaseStatus status = failedOrder.FailureReason switch
            {
                PurchaseFailureReason.UserCancelled => PurchaseStatus.Canceled,
                PurchaseFailureReason.DuplicateTransaction => PurchaseStatus.AlreadyOwned,
                _ => PurchaseStatus.Failed
            };

            string error = $"{failedOrder.FailureReason}: {failedOrder.Details}";
            TryCompletePendingPurchase(productId, new PurchaseResult(status, productId, null, error));
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            string productId = ExtractProductId(deferredOrder);
            TryCompletePendingPurchase(
                productId,
                new PurchaseResult(PurchaseStatus.Deferred, productId, deferredOrder.Info?.TransactionID));
        }

        private async UniTask<List<string>> ProcessOrdersAsync(Orders orders, CancellationToken ct)
        {
            var restoredProductIds = new List<string>();

            if (orders.ConfirmedOrders != null)
            {
                for (int i = 0; i < orders.ConfirmedOrders.Count; i++)
                {
                    ConfirmedOrder confirmed = orders.ConfirmedOrders[i];
                    string productId = ExtractProductId(confirmed);
                    if (string.IsNullOrEmpty(productId))
                    {
                        continue;
                    }

                    string transactionId = confirmed.Info?.TransactionID;
                    string receipt = ExtractReceipt(confirmed);
                    PurchaseStatus status = await _purchaseProcessor.ProcessPurchaseAsync(
                        productId,
                        transactionId,
                        receipt,
                        null,
                        ct);

                    if (status == PurchaseStatus.Succeeded || status == PurchaseStatus.AlreadyOwned)
                    {
                        restoredProductIds.Add(productId);
                    }
                }
            }

            if (orders.PendingOrders != null)
            {
                for (int i = 0; i < orders.PendingOrders.Count; i++)
                {
                    PendingOrder pending = orders.PendingOrders[i];
                    string productId = ExtractProductId(pending);
                    if (string.IsNullOrEmpty(productId))
                    {
                        continue;
                    }

                    string transactionId = pending.Info?.TransactionID;
                    string receipt = ExtractReceipt(pending);
                    PurchaseStatus status = await _purchaseProcessor.ProcessPurchaseAsync(
                        productId,
                        transactionId,
                        receipt,
                        () =>
                        {
                            _store?.ConfirmPurchase(pending);
                            return UniTask.CompletedTask;
                        },
                        ct);

                    if (status == PurchaseStatus.Succeeded || status == PurchaseStatus.AlreadyOwned)
                    {
                        restoredProductIds.Add(productId);
                    }
                }
            }

            return restoredProductIds;
        }

        private void TryCompletePendingPurchase(string productId, PurchaseResult result)
        {
            if (_pendingPurchaseTcs == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(productId) ||
                string.Equals(productId, _pendingPurchaseProductId, StringComparison.Ordinal))
            {
                _pendingPurchaseTcs.TrySetResult(result);
            }
        }

        private static string ExtractProductId(Order order)
        {
            IReadOnlyList<CartItem> items = order?.CartOrdered?.Items();
            if (items == null || items.Count == 0)
            {
                return null;
            }

            return items[0]?.Product?.definition?.id;
        }

        private static string ExtractReceipt(Order order)
        {
            if (order?.Info == null)
            {
                return null;
            }

            return order.Info.Apple?.jwsRepresentation ?? order.Info.Receipt;
        }
    }
}
