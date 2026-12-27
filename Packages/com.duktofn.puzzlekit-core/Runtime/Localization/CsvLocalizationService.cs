using System;
using System.Collections.Generic;
using System.Text;

namespace PuzzleKit.Core
{
    public sealed class CsvLocalizationService : ILocalizationService, IDisposable
    {
        private readonly string _defaultLocale;
        private readonly ISaveService _saveService;
        private readonly Dictionary<string, Dictionary<string, string>> _tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _supportedLocales = new List<string>();

        public CsvLocalizationService(LocalizationConfig config, ISaveService saveService = null)
        {
            _defaultLocale = config != null ? config.DefaultLocale : "en";
            _saveService = saveService;

            if (config != null && config.CsvAsset != null)
            {
                LoadCsv(config.CsvAsset.text);
            }
            else if (config != null)
            {
                for (int i = 0; i < config.Locales.Count; i++)
                {
                    string code = config.Locales[i].LocaleCode;
                    if (!string.IsNullOrWhiteSpace(code) && !_tables.ContainsKey(code))
                    {
                        _tables[code] = new Dictionary<string, string>(StringComparer.Ordinal);
                        _supportedLocales.Add(code);
                    }
                }
            }

            CurrentLocale = _defaultLocale;
            SyncFromSave();

            if (_saveService != null)
            {
                _saveService.StateReloaded += SyncFromSave;
            }
        }

        public string CurrentLocale { get; private set; }
        public IReadOnlyList<string> SupportedLocales => _supportedLocales;
        public event Action LocaleChanged;

        public void SyncFromSave()
        {
            string savedLocale = _saveService?.State?.settings?.localeCode;
            string targetLocale = !string.IsNullOrWhiteSpace(savedLocale) &&
                                  (_supportedLocales.Count == 0 || _tables.ContainsKey(savedLocale))
                ? savedLocale
                : _defaultLocale;

            if (string.Equals(CurrentLocale, targetLocale, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            CurrentLocale = targetLocale;
            LocaleChanged?.Invoke();
        }

        public void Dispose()
        {
            if (_saveService != null)
            {
                _saveService.StateReloaded -= SyncFromSave;
            }
        }

        public void LoadCsv(string csvText)
        {
            _tables.Clear();
            _supportedLocales.Clear();

            if (string.IsNullOrEmpty(csvText))
            {
                return;
            }

            List<List<string>> rows = ParseCsv(csvText);
            if (rows.Count == 0 || rows[0].Count < 2)
            {
                return;
            }

            List<string> header = rows[0];
            string[] columnLocales = new string[header.Count];
            for (int col = 1; col < header.Count; col++)
            {
                string localeCode = header[col].Trim();
                columnLocales[col] = localeCode;
                if (!string.IsNullOrEmpty(localeCode) && !_tables.ContainsKey(localeCode))
                {
                    _tables[localeCode] = new Dictionary<string, string>(StringComparer.Ordinal);
                    _supportedLocales.Add(localeCode);
                }
            }

            for (int rowIndex = 1; rowIndex < rows.Count; rowIndex++)
            {
                List<string> row = rows[rowIndex];
                if (row.Count == 0)
                {
                    continue;
                }

                string key = row[0].Trim();
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }

                int maxCol = Math.Min(row.Count, columnLocales.Length);
                for (int col = 1; col < maxCol; col++)
                {
                    string localeCode = columnLocales[col];
                    if (string.IsNullOrEmpty(localeCode))
                    {
                        continue;
                    }

                    _tables[localeCode][key] = row[col];
                }
            }
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            if (TryGetValue(CurrentLocale, key, out string localized))
            {
                return localized;
            }

            if (!string.Equals(CurrentLocale, _defaultLocale, StringComparison.OrdinalIgnoreCase) &&
                TryGetValue(_defaultLocale, key, out string fallback))
            {
                return fallback;
            }

            return $"[{key}]";
        }

        public string Get(string key, params object[] args)
        {
            string template = Get(key);
            if (args == null || args.Length == 0)
            {
                return template;
            }

            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return template;
            }
        }

        public void SetLocale(string localeCode)
        {
            if (string.IsNullOrWhiteSpace(localeCode))
            {
                return;
            }

            if (_supportedLocales.Count > 0 && !_tables.ContainsKey(localeCode))
            {
                return;
            }

            if (string.Equals(CurrentLocale, localeCode, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            CurrentLocale = localeCode;
            if (_saveService != null && _saveService.State != null && _saveService.State.settings != null)
            {
                _saveService.State.settings.localeCode = localeCode;
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }

            LocaleChanged?.Invoke();
        }

        private bool TryGetValue(string localeCode, string key, out string value)
        {
            if (!string.IsNullOrEmpty(localeCode) &&
                _tables.TryGetValue(localeCode, out Dictionary<string, string> table) &&
                table.TryGetValue(key, out value) &&
                !string.IsNullOrEmpty(value))
            {
                return true;
            }

            value = null;
            return false;
        }

        private static List<List<string>> ParseCsv(string text)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> currentRow = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;

            int startIndex = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
            for (int i = startIndex; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else
                {
                    if (c == '"' && field.Length == 0)
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        currentRow.Add(field.ToString());
                        field.Clear();
                    }
                    else if (c == '\r' || c == '\n')
                    {
                        if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                        {
                            i++;
                        }

                        currentRow.Add(field.ToString());
                        field.Clear();
                        rows.Add(currentRow);
                        currentRow = new List<string>();
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
            }

            if (field.Length > 0 || currentRow.Count > 0)
            {
                currentRow.Add(field.ToString());
                rows.Add(currentRow);
            }

            return rows;
        }
    }
}
