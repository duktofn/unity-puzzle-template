using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "PopupPriorityConfig", menuName = "PuzzleKit/UI/Popup Priority Config")]
    public sealed class PopupPriorityConfig : ScriptableObject
    {
        [SerializeField] private List<string> _orderedPopupIds = new List<string>();

        public IReadOnlyList<string> OrderedPopupIds => _orderedPopupIds;

        public int GetPriority(string popupId)
        {
            if (string.IsNullOrEmpty(popupId))
            {
                return int.MaxValue;
            }

            int index = _orderedPopupIds.IndexOf(popupId);
            return index >= 0 ? index : int.MaxValue;
        }
    }
}
