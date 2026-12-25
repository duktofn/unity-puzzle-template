using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace PuzzleKit.Core
{
    public sealed class UnityWebRequestLevelHttpClient : ILevelHttpClient
    {
        public async UniTask<string> GetTextAsync(string url, float timeoutSeconds, CancellationToken ct)
        {
            using UnityWebRequest request = UnityWebRequest.Get(url);
            request.timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds));

            using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(0.1f, timeoutSeconds)));
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

            await request.SendWebRequest().WithCancellation(linkedCts.Token);

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new InvalidOperationException(request.error);
            }

            return request.downloadHandler.text;
        }
    }
}
