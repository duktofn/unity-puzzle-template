namespace PuzzleKit.Core
{
    public interface IEconomyService
    {
        long GetBalance(string currencyId);
        bool CanAfford(Cost cost);
        bool TrySpend(Cost cost, string source);
        void Grant(string currencyId, long amount, string source);
        void SetBalance(string currencyId, long amount, string source);
        IReadOnlyObservableProperty<long> ObserveBalance(string currencyId);
    }
}
