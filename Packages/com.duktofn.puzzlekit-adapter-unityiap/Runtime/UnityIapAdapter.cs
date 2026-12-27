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
        private UniTaskCompletionSource<(bool success, string error)> _restoreCallTcs;
        private UniTaskCompletionSource<(Orders orders, string error)> _purchasesFetchedTcs;
        private UniTaskCompletionSource<PurchaseResult> _pendingPurchaseTcs;
        private string _pendingPurchaseProductId;
        private bool _eventsSubscribed;
        private bool _pendingOrderAwaitingStatus;
        private Order _syncConfirmedOrder;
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

            if (!IsStoreConnected())
            {
                return;
            }

            List<ProductDefinition> definitions = BuildProductDefinitions();
            _productsFetchedTcs = new UniTaskCompletionSource<bool>();
            bool productsLoaded;
            try
            {
                _store.FetchProducts(definitions);
                productsLoaded = await _productsFetchedTcs.Task.AttachExternalCancellation(ct);
            }
            finally
            {
                _productsFetchedTcs = null;
            }

            if (!productsLoaded || !IsStoreConnected())
            {
                return;
            }

            _store.ProcessPendingOrdersOnPurchasesFetched(false);

            _purchasesFetchedTcs = new UniTaskCompletionSource<(Orders orders, string error)>();
            (Orders orders, string error) fetchResult;
            try
            {
                _store.FetchPurchases();
                fetchResult = await _purchasesFetchedTcs.Task.AttachExternalCancellation(ct);
            }
            finally
            {
                _purchasesFetchedTcs = null;
            }

            if (!IsStoreConnected())
            {
                return;
            }

            if (fetchResult.orders == null)
            {
                return;
            }

            await ProcessOrdersAsync(fetchResult.orders, ct);

            if (IsStoreConnected())
            {
                _isInitialized = true;
            }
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
            if (ct.IsCancellationRequested)
            {
                return new PurchaseResult(PurchaseStatus.Canceled, productId, null, "Canceled");
            }

            if (!_isInitialized)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Store not initialized");
            }

            if (string.IsNullOrEmpty(productId) || !_productsById.TryGetValue(productId, out Product product) || !product.availableToPurchase)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Product unavailable");
            }

            if (_pendingPurchaseTcs != null)
            {
                return new PurchaseResult(PurchaseStatus.Failed, productId, null, "Purchase already in progress");
            }

            _pendingPurchaseProductId = productId;
            _pendingPurchaseTcs = new UniTaskCompletionSource<PurchaseResult>();

            try
            {
                using (ct.Register(() =>
                       {
                           _pendingPurchaseTcs?.TrySetResult(
                               new PurchaseResult(PurchaseStatus.Canceled, productId, null, "Canceled"));
                       }))
                {
                    if (ct.IsCancellationRequested)
                    {
                        return new PurchaseResult(PurchaseStatus.Canceled, productId, null, "Canceled");
                    }

                    _store.PurchaseProduct(product);
                    return await _pendingPurchaseTcs.Task;
                }
            }
            finally
            {
                _pendingPurchaseTcs = null;
                _pendingPurchaseProductId = null;
            }
        }

        public async UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct)
        {
            if (!_isInitialized)
            {
                return new RestoreResult(false, Array.Empty<string>(), "Store not initialized");
            }

            if (_purchasesFetchedTcs != null)
            {
                return new RestoreResult(false, Array.Empty<string>(), "Restore already in progress");
            }

            var restoreCallTcs = new UniTaskCompletionSource<(bool success, string error)>();
            _restoreCallTcs = restoreCallTcs;
            _purchasesFetchedTcs = new UniTaskCompletionSource<(Orders orders, string error)>();

            (Orders orders, string error) fetchResult;
            try
            {
                _store.RestoreTransactions((success, error) =>
                {
                    restoreCallTcs.TrySetResult((success, error));
                });

                (bool success, string error) restoreStatus = await restoreCallTcs.Task.AttachExternalCancellation(ct);
                if (!restoreStatus.success)
                {
                    string restoreError = string.IsNullOrEmpty(restoreStatus.error) ? "Failed to restore purchases" : restoreStatus.error;
                    return new RestoreResult(false, Array.Empty<string>(), restoreError);
                }

                fetchResult = await _purchasesFetchedTcs.Task.AttachExternalCancellation(ct);
            }
            finally
            {
                _restoreCallTcs?.TrySetResult((false, "Canceled"));
                _restoreCallTcs = null;
                _purchasesFetchedTcs?.TrySetResult((null, null));
                _purchasesFetchedTcs = null;
            }

            if (fetchResult.orders == null)
            {
                string error = string.IsNullOrEmpty(fetchResult.error) ? "Failed to fetch purchases" : fetchResult.error;
                return new RestoreResult(false, Array.Empty<string>(), error);
            }

            List<string> restoredIds = await ProcessOrdersAsync(fetchResult.orders, ct);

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
            _isInitialized = false;

            if (_store != null)
            {
                UnsubscribeStoreEvents();
                _store = null;
            }

            _productsFetchedTcs?.TrySetResult(false);
            _restoreCallTcs?.TrySetResult((false, "Disposed"));
            _purchasesFetchedTcs?.TrySetResult((null, "Disposed"));
            _pendingPurchaseTcs?.TrySetResult(
                new PurchaseResult(PurchaseStatus.Canceled, _pendingPurchaseProductId, null, "Disposed"));

            _disposeCts.Cancel();
            _disposeCts.Dispose();
        }

        private void SubscribeStoreEvents()
        {
            if (_eventsSubscribed || _store == null)
            {
                return;
            }

            _store.OnStoreDisconnected += HandleStoreDisconnected;
            _store.OnProductsFetched += HandleProductsFetched;
            _store.OnProductsFetchFailed += HandleProductsFetchFailed;
            _store.OnPurchasesFetched += HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            _store.OnPurchasePending += HandlePurchasePending;
            _store.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            _store.OnPurchaseFailed += HandlePurchaseFailed;
            _store.OnPurchaseDeferred += HandlePurchaseDeferred;
            _eventsSubscribed = true;
        }

        private void UnsubscribeStoreEvents()
        {
            if (!_eventsSubscribed || _store == null)
            {
                return;
            }

            _store.OnStoreDisconnected -= HandleStoreDisconnected;
            _store.OnProductsFetched -= HandleProductsFetched;
            _store.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _store.OnPurchasesFetched -= HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            _store.OnPurchasePending -= HandlePurchasePending;
            _store.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _store.OnPurchaseFailed -= HandlePurchaseFailed;
            _store.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _eventsSubscribed = false;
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

        private void HandleStoreDisconnected(StoreConnectionFailureDescription description)
        {
            string error = string.IsNullOrEmpty(description?.Message) ? "Store disconnected" : description.Message;
            _isInitialized = false;
            _productsFetchedTcs?.TrySetResult(false);
            _restoreCallTcs?.TrySetResult((false, error));
            _purchasesFetchedTcs?.TrySetResult((null, error));
            _pendingPurchaseTcs?.TrySetResult(
                new PurchaseResult(
                    PurchaseStatus.Failed,
                    _pendingPurchaseProductId,
                    null,
                    error));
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
                _purchasesFetchedTcs.TrySetResult((orders, null));
                return;
            }

            if (orders != null && !_disposed)
            {
                ProcessOrdersAsync(orders, _disposeCts.Token).Forget();
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            string error = string.IsNullOrEmpty(failure?.Message) ? "Failed to fetch purchases" : failure.Message;
            _purchasesFetchedTcs?.TrySetResult((null, error));
        }

        private bool IsStoreConnected()
        {
            return !_disposed && _store != null && _store.GetConnectionState() == ConnectionState.Connected;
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

            try
            {
                Order syncConfirmed = null;
                bool confirmInvoked = false;

                PurchaseStatus status = await _purchaseProcessor.ProcessPurchaseAsync(
                    productId,
                    transactionId,
                    receipt,
                    () =>
                    {
                        _syncConfirmedOrder = null;
                        _pendingOrderAwaitingStatus = true;
                        try
                        {
                            if (_store != null)
                            {
                                _store.ConfirmPurchase(order);
                                confirmInvoked = true;
                            }
                        }
                        finally
                        {
                            _pendingOrderAwaitingStatus = false;
                            syncConfirmed = _syncConfirmedOrder;
                            _syncConfirmedOrder = null;
                        }

                        return UniTask.CompletedTask;
                    },
                    ct);

                if (status == PurchaseStatus.AlreadyOwned)
                {
                    TryCompletePendingPurchase(productId, new PurchaseResult(PurchaseStatus.AlreadyOwned, productId, transactionId));
                }
                else if (status != PurchaseStatus.Succeeded)
                {
                    TryCompletePendingPurchase(productId, new PurchaseResult(status, productId, transactionId));
                }
                else if (syncConfirmed != null)
                {
                    HandlePurchaseConfirmed(syncConfirmed);
                }
                else if (!confirmInvoked)
                {
                    TryCompletePendingPurchase(productId, new PurchaseResult(PurchaseStatus.Succeeded, productId, transactionId));
                }
            }
            catch (Exception ex)
            {
                TryCompletePendingPurchase(productId, new PurchaseResult(PurchaseStatus.Failed, productId, transactionId, ex.Message));
            }
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (_pendingOrderAwaitingStatus)
            {
                _syncConfirmedOrder = order;
                return;
            }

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
