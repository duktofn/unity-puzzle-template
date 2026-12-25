using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class CurrencyDefinition
    {
        public string id;
        public string displayNameKey;
        public long initialBalance;
        public bool isHardCurrency;
    }
}
