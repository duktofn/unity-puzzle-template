using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace PuzzleKit.Core
{
    public sealed class RemoteConfigService : IRemoteConfigService
    {
        private readonly string _endpointUrl;
        private readonly string _cacheFilePath;
        private readonly Func<string, CancellationToken, UniTask<string>> _fetcher;
        private readonly float _timeoutSeconds;
        private readonly Dictionary<string, JToken> _overrides = new Dictionary<string, JToken>(StringComparer.Ordinal);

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
            if (string.IsNullOrEmpty(key) ||
                !_overrides.TryGetValue(key, out JToken token) ||
                token == null ||
                token.Type == JTokenType.Null)
            {
                return false;
            }

            Type targetType = typeof(T);
            if (targetType == typeof(string))
            {
                string str = token.Type == JTokenType.String
                    ? token.Value<string>()
                    : token.ToString(Formatting.None);
                value = (T)(object)str;
                return true;
            }

            if (token.Type == JTokenType.String)
            {
                string raw = token.Value<string>();
                if (IsPrimitiveNumericOrBool(targetType))
                {
                    if (TryParsePrimitiveString(raw, targetType, out object parsed))
                    {
                        value = (T)parsed;
                        return true;
                    }

                    return false;
                }

                try
                {
                    T deserialized = JsonConvert.DeserializeObject<T>(raw);
                    if (deserialized != null || targetType.IsValueType)
                    {
                        value = deserialized;
                        return true;
                    }
                }
                catch (Exception)
                {
                    return false;
                }

                return false;
            }

            if (targetType == typeof(int) && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float))
            {
                try
                {
                    if (token.Type == JTokenType.Integer)
                    {
                        value = (T)(object)token.Value<int>();
                        return true;
                    }

                    double d = Convert.ToDouble(((JValue)token).Value, CultureInfo.InvariantCulture);
                    if (TryConvertDoubleToInt(d, out int intVal))
                    {
                        value = (T)(object)intVal;
                        return true;
                    }
                }
                catch (Exception)
                {
                }

                return false;
            }

            if (targetType == typeof(long) && (token.Type == JTokenType.Integer || token.Type == JTokenType.Float))
            {
                try
                {
                    if (token.Type == JTokenType.Integer)
                    {
                        value = (T)(object)token.Value<long>();
                        return true;
                    }

                    double d = Convert.ToDouble(((JValue)token).Value, CultureInfo.InvariantCulture);
                    if (TryConvertDoubleToLong(d, out long longVal))
                    {
                        value = (T)(object)longVal;
                        return true;
                    }
                }
                catch (Exception)
                {
                }

                return false;
            }

            if (targetType == typeof(float) && (token.Type == JTokenType.Float || token.Type == JTokenType.Integer))
            {
                try
                {
                    float f = Convert.ToSingle(((JValue)token).Value, CultureInfo.InvariantCulture);
                    if (!float.IsNaN(f) && !float.IsInfinity(f))
                    {
                        value = (T)(object)f;
                        return true;
                    }
                }
                catch (Exception)
                {
                }

                return false;
            }

            if (targetType == typeof(double) && (token.Type == JTokenType.Float || token.Type == JTokenType.Integer))
            {
                try
                {
                    double d = Convert.ToDouble(((JValue)token).Value, CultureInfo.InvariantCulture);
                    if (!double.IsNaN(d) && !double.IsInfinity(d))
                    {
                        value = (T)(object)d;
                        return true;
                    }
                }
                catch (Exception)
                {
                }

                return false;
            }

            if (targetType == typeof(bool) && token.Type == JTokenType.Boolean)
            {
                value = (T)(object)token.Value<bool>();
                return true;
            }

            if (token.Type == JTokenType.Object || token.Type == JTokenType.Array)
            {
                try
                {
                    T converted = token.ToObject<T>();
                    if (converted != null || targetType.IsValueType)
                    {
                        value = converted;
                        return true;
                    }
                }
                catch (Exception)
                {
                    return false;
                }
            }

            return false;
        }

        private static bool IsPrimitiveNumericOrBool(Type targetType)
        {
            return targetType == typeof(int) ||
                   targetType == typeof(long) ||
                   targetType == typeof(float) ||
                   targetType == typeof(double) ||
                   targetType == typeof(bool);
        }

        private static bool TryParsePrimitiveString(string raw, Type targetType, out object parsed)
        {
            if (targetType == typeof(int))
            {
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intVal))
                {
                    parsed = intVal;
                    return true;
                }

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) &&
                    TryConvertDoubleToInt(d, out int wholeInt))
                {
                    parsed = wholeInt;
                    return true;
                }

                parsed = null;
                return false;
            }

            if (targetType == typeof(float) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatVal) &&
                !float.IsNaN(floatVal) &&
                !float.IsInfinity(floatVal))
            {
                parsed = floatVal;
                return true;
            }

            if (targetType == typeof(long))
            {
                if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
                {
                    parsed = longVal;
                    return true;
                }

                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) &&
                    TryConvertDoubleToLong(d, out long wholeLong))
                {
                    parsed = wholeLong;
                    return true;
                }

                parsed = null;
                return false;
            }

            if (targetType == typeof(bool) && bool.TryParse(raw, out bool boolVal))
            {
                parsed = boolVal;
                return true;
            }

            if (targetType == typeof(double) &&
                double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal) &&
                !double.IsNaN(doubleVal) &&
                !double.IsInfinity(doubleVal))
            {
                parsed = doubleVal;
                return true;
            }

            parsed = null;
            return false;
        }

        private static bool TryConvertDoubleToInt(double d, out int result)
        {
            if (!double.IsNaN(d) &&
                !double.IsInfinity(d) &&
                Math.Truncate(d) == d &&
                d >= int.MinValue &&
                d <= int.MaxValue)
            {
                result = (int)d;
                return true;
            }

            result = 0;
            return false;
        }

        private static bool TryConvertDoubleToLong(double d, out long result)
        {
            if (!double.IsNaN(d) &&
                !double.IsInfinity(d) &&
                Math.Truncate(d) == d &&
                d >= long.MinValue &&
                d < (double)long.MaxValue)
            {
                result = (long)d;
                return true;
            }

            result = 0;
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

        private void MergeDictionary(Dictionary<string, JToken> source)
        {
            if (source == null)
            {
                return;
            }

            foreach (KeyValuePair<string, JToken> pair in source)
            {
                if (!string.IsNullOrEmpty(pair.Key) && pair.Value != null && pair.Value.Type != JTokenType.Null)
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

            string tempPath = _cacheFilePath + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(_cacheFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                byte[] bytes = Encoding.UTF8.GetBytes(json);
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(_cacheFilePath))
                {
                    File.Replace(tempPath, _cacheFilePath, null);
                }
                else
                {
                    File.Move(tempPath, _cacheFilePath);
                }
            }
            catch (Exception)
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }
    }
}
