using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public struct Cost : IEquatable<Cost>
    {
        public string currencyId;
        public long amount;

        public Cost(string currencyId, long amount)
        {
            this.currencyId = currencyId;
            this.amount = amount;
        }

        public bool Equals(Cost other)
        {
            return amount == other.amount && string.Equals(currencyId, other.currencyId, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is Cost other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(currencyId, amount);
        }
    }
}
