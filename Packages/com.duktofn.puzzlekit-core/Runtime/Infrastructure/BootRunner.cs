using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class BootRunner : IDisposable
    {
        private readonly IReadOnlyList<IBootTask> _tasks;
        private readonly ISceneNavigator _sceneNavigator;
        private readonly BootConfig _config;
        private readonly ISaveService _saveService;
        private readonly BackgroundRetryRunner _retryRunner;
        private readonly ObservableProperty<float> _progress = new ObservableProperty<float>(0f);
        private readonly ObservableProperty<bool> _isCompleted = new ObservableProperty<bool>(false);

        public BootRunner(
            IReadOnlyList<IBootTask> tasks,
            ISceneNavigator sceneNavigator,
            BootConfig config,
            ISaveService saveService = null,
            BackgroundRetryRunner retryRunner = null)
        {
            _tasks = tasks ?? Array.Empty<IBootTask>();
            _sceneNavigator = sceneNavigator;
            _config = config;
            _saveService = saveService;
            _retryRunner = retryRunner;
        }

        public IReadOnlyObservableProperty<float> Progress => _progress;
        public IReadOnlyObservableProperty<bool> IsCompleted => _isCompleted;
        public string ResolvedNextScene { get; private set; }

        public async UniTask RunAsync(CancellationToken ct)
        {
            List<IBootTask> localTasks = new List<IBootTask>();
            List<IBootTask> networkTasks = new List<IBootTask>();

            for (int i = 0; i < _tasks.Count; i++)
            {
                IBootTask task = _tasks[i];
                if (task.Stage == BootStage.LocalCritical)
                {
                    localTasks.Add(task);
                }
                else
                {
                    networkTasks.Add(task);
                }
            }

            localTasks.Sort(CompareOrder);
            networkTasks.Sort(CompareOrder);

            _progress.SetValue(0f);

            for (int i = 0; i < localTasks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                await localTasks[i].ExecuteAsync(ct);
                _progress.SetValue(0.6f * (i + 1) / localTasks.Count);
            }

            if (localTasks.Count == 0)
            {
                _progress.SetValue(0.6f);
            }

            if (networkTasks.Count > 0)
            {
                await RunNetworkStageAsync(networkTasks, ct);
            }

            if (_retryRunner != null && _retryRunner.PendingCount > 0)
            {
                _retryRunner.RunPendingAsync(CancellationToken.None).Forget();
            }

            _progress.SetValue(0.9f);
            ResolvedNextScene = ResolveNextScene();

            if (!string.IsNullOrEmpty(ResolvedNextScene))
            {
                await _sceneNavigator.LoadSceneAsync(ResolvedNextScene, ct);
            }

            _progress.SetValue(1f);
            _isCompleted.SetValue(true);
        }

        public string ResolveNextScene()
        {
            if (_config == null)
            {
                return "Home";
            }

            bool isFirstTime = _saveService != null &&
                               _saveService.IsLoaded &&
                               _saveService.State != null &&
                               _saveService.State.currentLevelIndex == 0;

            return _config.FirstTimeDirectToLevel1 && isFirstTime
                ? _config.GameplaySceneName
                : _config.HomeSceneName;
        }

        public void Dispose()
        {
            _progress.Dispose();
            _isCompleted.Dispose();
        }

        private async UniTask RunNetworkStageAsync(List<IBootTask> networkTasks, CancellationToken ct)
        {
            float timeoutSeconds = _config != null ? Mathf.Max(0.1f, _config.NetworkStageTimeoutSeconds) : 4f;
            using CancellationTokenSource timeoutCts = new CancellationTokenSource();
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            using IDisposable timeoutTimer = timeoutCts.CancelAfterSlim(TimeSpan.FromSeconds(timeoutSeconds), DelayType.Realtime);

            UniTask timeoutWait = UniTask.WaitUntilCanceled(linkedCts.Token);
            UniTask[] parallelTasks = new UniTask[networkTasks.Count];
            for (int i = 0; i < networkTasks.Count; i++)
            {
                parallelTasks[i] = ExecuteNetworkTaskSafeAsync(networkTasks[i], linkedCts.Token, ct);
            }

            UniTask allTasks = UniTask.WhenAll(parallelTasks);
            await UniTask.WhenAny(allTasks, timeoutWait);
            timeoutCts.Cancel();
            ct.ThrowIfCancellationRequested();
        }

        private static async UniTask ExecuteNetworkTaskSafeAsync(IBootTask task, CancellationToken linkedCt, CancellationToken externalCt)
        {
            try
            {
                await task.ExecuteAsync(linkedCt);
            }
            catch (OperationCanceledException) when (!externalCt.IsCancellationRequested)
            {
                Debug.LogWarning($"Boot network task '{task.GetType().Name}' timed out.");
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Boot network task '{task.GetType().Name}' failed: {ex.Message}");
            }
        }

        private static int CompareOrder(IBootTask a, IBootTask b)
        {
            return a.Order.CompareTo(b.Order);
        }
    }
}
