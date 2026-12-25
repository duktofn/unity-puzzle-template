namespace PuzzleKit.Core
{
    public interface IInventoryService
    {
        int GetCount(string itemId);
        void Add(string itemId, int amount, string source);
        bool TryConsume(string itemId, int amount, string source);
        void SetCount(string itemId, int count, string source);
        IReadOnlyObservableProperty<int> ObserveCount(string itemId);
    }
}
