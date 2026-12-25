namespace PuzzleKit.Core
{
    public readonly struct PurchaseResult
    {
        public PurchaseStatus Status { get; }
        public string ProductId { get; }
        public string TransactionId { get; }
        public string Error { get; }

        public PurchaseResult(PurchaseStatus status, string productId, string transactionId, string error = null)
        {
            Status = status;
            ProductId = productId;
            TransactionId = transactionId;
            Error = error;
        }
    }
}
