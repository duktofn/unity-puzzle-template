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
        private const double MaxAgeSeconds = 31536000d;

        public async UniTask<DateTime?> FetchUtcAsync(string endpoint, float timeoutSeconds, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                return null;
            }

            var headResult = await SendProbeAsync(endpoint, UnityWebRequest.kHttpVerbHEAD, timeoutSeconds, ct);
            if (headResult.Utc.HasValue)
            {
                return headResult.Utc;
            }

            if (headResult.ResponseCode <= 0)
            {
                return null;
            }

            var getResult = await SendProbeAsync(endpoint, UnityWebRequest.kHttpVerbGET, timeoutSeconds, ct);
            return getResult.Utc;
        }

        private static async UniTask<(DateTime? Utc, long ResponseCode)> SendProbeAsync(
            string endpoint,
            string method,
            float timeoutSeconds,
            CancellationToken ct)
        {
            UnityWebRequest request = null;
            try
            {
                request = new UnityWebRequest(endpoint, method);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds));
                request.SetRequestHeader("Cache-Control", "no-cache, no-store");
                request.SetRequestHeader("Pragma", "no-cache");

                await request.SendWebRequest().ToUniTask(cancellationToken: ct);
                return (ParseServerUtc(request.GetResponseHeader("Date"), request.GetResponseHeader("Age")), request.responseCode);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                if (request == null)
                {
                    return (null, 0);
                }

                return (ParseServerUtc(request.GetResponseHeader("Date"), request.GetResponseHeader("Age")), request.responseCode);
            }
            finally
            {
                request?.Dispose();
            }
        }

        public static DateTime? ParseServerUtc(string dateHeader, string ageHeader)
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
                double.IsFinite(ageSeconds) &&
                ageSeconds > 0d &&
                ageSeconds <= MaxAgeSeconds &&
                ageSeconds <= (DateTime.MaxValue - utc).TotalSeconds - 0.001d)
            {
                utc = utc.AddSeconds(ageSeconds);
            }

            return utc;
        }
    }
}
