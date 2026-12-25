using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "LocalizationConfig", menuName = "PuzzleKit/Localization/Localization Config")]
    public sealed class LocalizationConfig : ScriptableObject
    {
        [SerializeField] private string _defaultLocale = "en";
        [SerializeField] private TextAsset _csvAsset;
        [SerializeField] private List<LocaleEntry> _locales = new List<LocaleEntry>();

        public string DefaultLocale => string.IsNullOrWhiteSpace(_defaultLocale) ? "en" : _defaultLocale;
        public TextAsset CsvAsset => _csvAsset;
        public IReadOnlyList<LocaleEntry> Locales => _locales;

        public TMP_FontAsset GetFallbackFont(string localeCode)
        {
            if (string.IsNullOrEmpty(localeCode))
            {
                return null;
            }

            for (int i = 0; i < _locales.Count; i++)
            {
                if (string.Equals(_locales[i].LocaleCode, localeCode, StringComparison.OrdinalIgnoreCase))
                {
                    return _locales[i].FallbackFont;
                }
            }

            return null;
        }

        [Serializable]
        public sealed class LocaleEntry
        {
            [SerializeField] private string _localeCode = "en";
            [SerializeField] private TMP_FontAsset _fallbackFont;

            public string LocaleCode => _localeCode;
            public TMP_FontAsset FallbackFont => _fallbackFont;
        }
    }
}
