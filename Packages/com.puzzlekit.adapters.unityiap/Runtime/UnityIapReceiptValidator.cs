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

        public UnityIapReceiptValidator(
            byte[] googlePlayTangle = null,
            Func<string, string, string, CancellationToken, UniTask<bool>> serverValidator = null)
        {
            _googlePlayTangle = googlePlayTangle;
            _serverValidator = serverValidator;
        }

        public async UniTask<bool> ValidateAsync(string productId, string transactionId, string receipt, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(receipt))
            {
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_googlePlayTangle != null && _googlePlayTangle.Length > 0)
            {
                try
                {
                    var validator = new CrossPlatformValidator(_googlePlayTangle, Application.identifier);
                    validator.Validate(receipt);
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
    }
}
