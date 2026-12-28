using System;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    [Serializable]
    public sealed class HomePopupButtonSlot
    {
        public string PopupId;
        public Button Button;
        public RectTransform BadgeRoot;
        public bool VisibleByDefault = true;
    }
}
