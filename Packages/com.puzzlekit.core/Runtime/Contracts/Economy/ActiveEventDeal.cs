using System;

namespace PuzzleKit.Core
{
    public readonly struct ActiveEventDeal
    {
        public string Id { get; }
        public string TitleKey { get; }
        public DateTime EndsAtUtc { get; }
        public bool IsPersonalCountdown { get; }
        public bool IsClaimed { get; }

        public ActiveEventDeal(string id, string titleKey, DateTime endsAtUtc, bool isPersonalCountdown, bool isClaimed)
        {
            Id = id;
            TitleKey = titleKey;
            EndsAtUtc = endsAtUtc;
            IsPersonalCountdown = isPersonalCountdown;
            IsClaimed = isClaimed;
        }
    }
}
