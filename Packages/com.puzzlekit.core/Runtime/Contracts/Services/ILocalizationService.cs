using System;
using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public interface ILocalizationService
    {
        string CurrentLocale { get; }
        IReadOnlyList<string> SupportedLocales { get; }
        event Action LocaleChanged;
        string Get(string key);
        string Get(string key, params object[] args);
        void SetLocale(string localeCode);
    }
}
