using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Purchasing.Security;
#endif

namespace PuzzleKit.Adapters.UnityIAP
{
    public sealed class UnityIapReceiptValidator : IReceiptValidator
    {
        private readonly byte[] _googlePlayTangle;
        private readonly Func<string, string, string, CancellationToken, UniTask<bool>> _serverValidator;
#if UNITY_ANDROID && !UNITY_EDITOR
        private readonly IapConfig _config;
#endif

        public UnityIapReceiptValidator(
            byte[] googlePlayTangle = null,
            Func<string, string, string, CancellationToken, UniTask<bool>> serverValidator = null,
            IapConfig config = null)
        {
            _googlePlayTangle = googlePlayTangle;
            _serverValidator = serverValidator;
#if UNITY_ANDROID && !UNITY_EDITOR
            _config = config;
#endif
        }

        public async UniTask<bool> ValidateAsync(string productId, string transactionId, string receipt, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(receipt))
            {
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR && !PUZZLEKIT_DEBUG
            if (!Debug.isDebugBuild && (_googlePlayTangle == null || _googlePlayTangle.Length == 0) && _serverValidator == null)
            {
                return false;
            }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_googlePlayTangle != null && _googlePlayTangle.Length > 0)
            {
                try
                {
                    var validator = new CrossPlatformValidator(_googlePlayTangle, Application.identifier);
                    IPurchaseReceipt[] results = validator.Validate(receipt);
                    if (!HasMatchingGooglePlayReceipt(results, productId, transactionId))
                    {
                        return false;
                    }
                }
                catch (IAPSecurityException)
                {
                    return false;
                }
            }
#endif

            if (_serverValidator != null)
            {
                return await _serverValidator(productId, transactionId, receipt, ct);
            }

            return true;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private bool HasMatchingGooglePlayReceipt(IPurchaseReceipt[] results, string productId, string transactionId)
        {
            if (results == null || results.Length == 0)
            {
                return false;
            }

            IapProductDefinition definition = _config != null ? _config.FindProduct(productId) : null;
            string expectedStoreSku = definition != null && !string.IsNullOrEmpty(definition.storeIdGoogle)
                ? definition.storeIdGoogle
                : productId;

            for (int i = 0; i < results.Length; i++)
            {
                if (results[i] is not GooglePlayReceipt googleReceipt)
                {
                    continue;
                }

                if (googleReceipt.purchaseState != GooglePurchaseState.Purchased)
                {
                    continue;
                }

                bool productMatches =
                    string.Equals(googleReceipt.productID, productId, StringComparison.Ordinal) ||
                    (!string.IsNullOrEmpty(expectedStoreSku) &&
                     string.Equals(googleReceipt.productID, expectedStoreSku, StringComparison.Ordinal));
                if (!productMatches)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(transactionId) &&
                    !string.Equals(googleReceipt.transactionID, transactionId, StringComparison.Ordinal))
                {
                    continue;
                }

                return true;
            }

            return false;
        }
#endif
    }
}
