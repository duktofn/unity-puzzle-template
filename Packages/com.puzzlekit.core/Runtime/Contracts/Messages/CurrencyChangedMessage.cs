namespace PuzzleKit.Core
{
    public readonly struct CurrencyChangedMessage
    {
        public string CurrencyId { get; }
        public long Delta { get; }
        public long NewBalance { get; }
        public string Source { get; }

        public CurrencyChangedMessage(string currencyId, long delta, long newBalance, string source)
        {
            CurrencyId = currencyId;
            Delta = delta;
            NewBalance = newBalance;
            Source = source;
        }
    }
}
