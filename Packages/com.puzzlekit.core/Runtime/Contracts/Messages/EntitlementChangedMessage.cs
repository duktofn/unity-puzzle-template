namespace PuzzleKit.Core
{
    public readonly struct EntitlementChangedMessage
    {
        public string ProductId { get; }
        public bool IsOwned { get; }

        public EntitlementChangedMessage(string productId, bool isOwned)
        {
            ProductId = productId;
            IsOwned = isOwned;
        }
    }
}
