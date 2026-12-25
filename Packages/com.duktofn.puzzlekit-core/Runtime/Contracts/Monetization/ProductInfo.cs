namespace PuzzleKit.Core
{
    public readonly struct ProductInfo
    {
        public string ProductId { get; }
        public string LocalizedPrice { get; }
        public decimal Price { get; }
        public string CurrencyCode { get; }
        public bool IsConsumable { get; }
        public bool IsAvailable { get; }

        public ProductInfo(string productId, string localizedPrice, decimal price, string currencyCode, bool isConsumable, bool isAvailable)
        {
            ProductId = productId;
            LocalizedPrice = localizedPrice;
            Price = price;
            CurrencyCode = currencyCode;
            IsConsumable = isConsumable;
            IsAvailable = isAvailable;
        }
    }
}
