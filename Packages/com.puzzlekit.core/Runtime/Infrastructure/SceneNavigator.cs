using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PuzzleKit.Core
{
    public sealed class SceneNavigator : ISceneNavigator
    {
        public string CurrentSceneName => SceneManager.GetActiveScene().name;

        public async UniTask LoadSceneAsync(string sceneName, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
            if (operation == null)
            {
                throw new InvalidOperationException($"Failed to start loading scene '{sceneName}'.");
            }

            await operation.ToUniTask(cancellationToken: ct);
        }
    }
}
