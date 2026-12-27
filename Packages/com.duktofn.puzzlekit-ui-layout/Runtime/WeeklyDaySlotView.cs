using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    [Serializable]
    public sealed class WeeklyDaySlotView
    {
        public RectTransform Root;
        public Image RewardIconImage;
        public TMP_Text AmountText;
        public GameObject ClaimedMark;
        public GameObject CurrentHighlight;

        private long _cachedAmount;
        private bool _hasCachedAmount;

        public void ResetCache()
        {
            _hasCachedAmount = false;
        }

        public void Apply(Sprite icon, long amount, bool isClaimed, bool isCurrent)
        {
            if (RewardIconImage != null && icon != null)
            {
                RewardIconImage.sprite = icon;
            }

            if (AmountText != null && (!_hasCachedAmount || _cachedAmount != amount))
            {
                _cachedAmount = amount;
                _hasCachedAmount = true;
                UILayoutHelpers.SetLongText(AmountText, amount);
            }

            if (ClaimedMark != null)
            {
                ClaimedMark.SetActive(isClaimed);
            }

            if (CurrentHighlight != null)
            {
                CurrentHighlight.SetActive(isCurrent);
            }
        }
    }
}
