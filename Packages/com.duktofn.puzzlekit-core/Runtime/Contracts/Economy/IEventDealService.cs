using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public interface IEventDealService
    {
        IReadOnlyList<ActiveEventDeal> GetActiveDeals();
        bool TryUnlockPersonalDeal(string dealId);
        void MarkDealClaimed(string dealId);
    }
}
