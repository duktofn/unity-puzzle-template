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
        private UniTask<bool> _initTask;
        private bool _isInitializing;

        public bool IsReady { get; private set; }
        public event Action Ready;

        public UniTask<bool> InitializeAsync(CancellationToken ct)
        {
            if (IsReady)
            {
                return UniTask.FromResult(true);
            }

            if (!_isInitializing)
            {
                _isInitializing = true;
                _initTask = RunInitializeAsync().Preserve();
            }

            return AwaitWithCancellationAsync(_initTask, ct);
        }

        private async UniTask<bool> RunInitializeAsync()
        {
            try
            {
                DependencyStatus status = await FirebaseApp.CheckAndFixDependenciesAsync().AsUniTask();
                await UniTask.SwitchToMainThread();
                if (status == DependencyStatus.Available)
                {
                    _ = FirebaseApp.DefaultInstance;
                    IsReady = true;
                    Ready?.Invoke();
                    return true;
                }

                Debug.LogWarning($"Firebase dependencies unavailable: {status}");
                return false;
            }
            catch (Exception ex)
            {
                await UniTask.SwitchToMainThread();
                Debug.LogWarning($"Firebase initialization failed: {ex.Message}");
                return false;
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private static async UniTask<bool> AwaitWithCancellationAsync(UniTask<bool> task, CancellationToken ct)
        {
            try
            {
                return await task.AttachExternalCancellation(ct);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }
    }
}
#endif
