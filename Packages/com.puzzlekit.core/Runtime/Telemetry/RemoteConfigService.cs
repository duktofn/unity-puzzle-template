using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine.Networking;

namespace PuzzleKit.Core
{
    public sealed class RemoteConfigService : IRemoteConfigService
    {
        private readonly string _endpointUrl;
        private readonly string _cacheFilePath;
        private readonly Func<string, CancellationToken, UniTask<string>> _fetcher;
        private readonly float _timeoutSeconds;
        private readonly Dictionary<string, string> _overrides = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool IsFetched { get; private set; }
        public RemoteConfigData CurrentData { get; private set; } = new RemoteConfigData();

        public RemoteConfigService(
            string endpointUrl,
            string cacheFilePath = null,
            Func<string, CancellationToken, UniTask<string>> fetcher = null,
            float timeoutSeconds = 5f)
        {
            _endpointUrl = endpointUrl;
            _cacheFilePath = cacheFilePath;
            _timeoutSeconds = timeoutSeconds;
            _fetcher = fetcher ?? FetchWithUnityWebRequestAsync;
            TryLoadCache();
        }

        public async UniTask<bool> FetchAsync(CancellationToken ct)
        {
            if (string.IsNullOrEmpty(_endpointUrl))
            {
                return false;
            }

            try
            {
                string json = await _fetcher(_endpointUrl, ct);
                if (!TryApplyJson(json))
                {
                    return false;
                }

                TryWriteCache(json);
                IsFetched = true;
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool TryGetOverride<T>(string key, out T value)
        {
            value = default;
            if (string.IsNullOrEmpty(key) || !_overrides.TryGetValue(key, out string raw))
            {
                return false;
            }

            Type targetType = typeof(T);
            if (targetType == typeof(string))
            {
                value = (T)(object)raw;
                return true;
            }

            if (targetType == typeof(int) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intVal))
            {
                value = (T)(object)intVal;
                return true;
            }

            if (targetType == typeof(float) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatVal))
            {
                value = (T)(object)floatVal;
                return true;
            }

            if (targetType == typeof(long) && long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
            {
                value = (T)(object)longVal;
                return true;
            }

            if (targetType == typeof(bool) && bool.TryParse(raw, out bool boolVal))
            {
                value = (T)(object)boolVal;
                return true;
            }

            if (targetType == typeof(double) && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal))
            {
                value = (T)(object)doubleVal;
                return true;
            }

            return false;
        }

        private async UniTask<string> FetchWithUnityWebRequestAsync(string url, CancellationToken ct)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = Math.Max(1, (int)Math.Ceiling(_timeoutSeconds));
                await request.SendWebRequest().ToUniTask(cancellationToken: ct);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    return null;
                }

                return request.downloadHandler.text;
            }
        }

        private bool TryApplyJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            RemoteConfigData parsed;
            try
            {
                parsed = JsonConvert.DeserializeObject<RemoteConfigData>(json);
            }
            catch (JsonException)
            {
                return false;
            }

            if (parsed == null)
            {
                return false;
            }

            CurrentData = parsed;
            _overrides.Clear();
            MergeDictionary(parsed.priceOverrides);
            MergeDictionary(parsed.adsOverrides);
            MergeDictionary(parsed.eventOverrides);
            return true;
        }

        private void MergeDictionary(Dictionary<string, string> source)
        {
            if (source == null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> pair in source)
            {
                if (!string.IsNullOrEmpty(pair.Key))
                {
                    _overrides[pair.Key] = pair.Value;
                }
            }
        }

        private void TryLoadCache()
        {
            if (string.IsNullOrEmpty(_cacheFilePath) || !File.Exists(_cacheFilePath))
            {
                return;
            }

            try
            {
                TryApplyJson(File.ReadAllText(_cacheFilePath));
            }
            catch (Exception)
            {
            }
        }

        private void TryWriteCache(string json)
        {
            if (string.IsNullOrEmpty(_cacheFilePath))
            {
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(_cacheFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(_cacheFilePath, json);
            }
            catch (Exception)
            {
            }
        }
    }
}
