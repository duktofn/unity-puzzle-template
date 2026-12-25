using System;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace PuzzleKit.Core
{
    public sealed class UnityWebRequestTimeProbe : ITimeHttpProbe
    {
        public async UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return null;
            }

            var utc = await SendProbeAsync(endpoint, UnityWebRequest.kHttpVerbHEAD, timeoutSeconds, ct);
            if (utc.HasValue)
            {
                return utc;
            }

            return await SendProbeAsync(endpoint, UnityWebRequest.kHttpVerbGET, timeoutSeconds, ct);
        }

        private static async UniTask<DateTime?> SendProbeAsync(
            string endpoint,
            string method,
            float timeoutSeconds,
            CancellationToken ct)
        {
            using var request = new UnityWebRequest(endpoint, method);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds));
            request.SetRequestHeader("Cache-Control", "no-cache");

            try
            {
                await request.SendWebRequest().ToUniTask(cancellationToken: ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }

            return ParseServerUtc(request.GetResponseHeader("Date"), request.GetResponseHeader("Age"));
        }

        private static DateTime? ParseServerUtc(string dateHeader, string ageHeader)
        {
            if (string.IsNullOrWhiteSpace(dateHeader))
            {
                return null;
            }

            if (!DateTimeOffset.TryParse(
                    dateHeader,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                return null;
            }

            var utc = parsed.UtcDateTime;
            if (!string.IsNullOrWhiteSpace(ageHeader) &&
                double.TryParse(ageHeader, NumberStyles.Float, CultureInfo.InvariantCulture, out var ageSeconds) &&
                ageSeconds > 0d)
            {
                utc = utc.AddSeconds(ageSeconds);
            }

            return utc;
        }
    }
}
