#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_APP
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Firebase;
using UnityEngine;

namespace PuzzleKit.Adapters.Firebase
{
    public sealed class FirebaseBootstrap
    {
        public bool IsReady { get; private set; }

        public async UniTask<bool> InitializeAsync(CancellationToken ct)
        {
            if (IsReady)
            {
                return true;
            }

            try
            {
                DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync().AsUniTask().AttachExternalCancellation(ct);
                IsReady = status == DependencyStatus.Available;
                if (!IsReady)
                {
                    Debug.LogWarning($"Firebase dependencies unavailable: {status}");
                }

                return IsReady;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Firebase initialization failed: {ex.Message}");
                return false;
            }
        }
    }
}
#endif
