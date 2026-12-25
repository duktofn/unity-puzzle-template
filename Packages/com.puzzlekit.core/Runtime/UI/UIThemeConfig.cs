using TMPro;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "UIThemeConfig", menuName = "PuzzleKit/UI/Theme Config")]
    public sealed class UIThemeConfig : ScriptableObject
    {
        [SerializeField] private Color _primaryColor = new Color(0.18f, 0.52f, 0.96f, 1f);
        [SerializeField] private Color _secondaryColor = new Color(0.32f, 0.36f, 0.48f, 1f);
        [SerializeField] private Color _accentColor = new Color(1f, 0.76f, 0.14f, 1f);
        [SerializeField] private Color _backgroundColor = new Color(0.09f, 0.11f, 0.16f, 1f);
        [SerializeField] private Color _textPrimaryColor = Color.white;
        [SerializeField] private Color _textSecondaryColor = new Color(0.75f, 0.8f, 0.88f, 1f);
        [SerializeField] private TMP_FontAsset _primaryFont;
        [SerializeField] private Sprite _primaryButtonSprite;
        [SerializeField] private Sprite _secondaryButtonSprite;
        [SerializeField] private Sprite _panelRoundedSprite;

        public Color PrimaryColor => _primaryColor;
        public Color SecondaryColor => _secondaryColor;
        public Color AccentColor => _accentColor;
        public Color BackgroundColor => _backgroundColor;
        public Color TextPrimaryColor => _textPrimaryColor;
        public Color TextSecondaryColor => _textSecondaryColor;
        public TMP_FontAsset PrimaryFont => _primaryFont;
        public Sprite PrimaryButtonSprite => _primaryButtonSprite;
        public Sprite SecondaryButtonSprite => _secondaryButtonSprite;
        public Sprite PanelRoundedSprite => _panelRoundedSprite;
    }
}
