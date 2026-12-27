using UnityEngine;

namespace PuzzleKit.GameFeel
{
    [CreateAssetMenu(fileName = "UIGameFeelPreset", menuName = "PuzzleKit/UI/Game Feel Preset")]
    public sealed class UIGameFeelPreset : ScriptableObject
    {
        [SerializeField] private float _buttonPressScale = 0.92f;
        [SerializeField] private float _buttonPressDuration = 0.08f;
        [SerializeField] private float _buttonReleaseDuration = 0.16f;
        [SerializeField] private float _buttonPunchStrength = 0.12f;
        [SerializeField] private float _popupDimAlpha = 0.6f;
        [SerializeField] private float _popupDimDuration = 0.2f;
        [SerializeField] private float _popupStartScale = 0.85f;
        [SerializeField] private float _popupShowDuration = 0.28f;
        [SerializeField] private float _popupHideDuration = 0.16f;
        [SerializeField] private float _tabSpringDuration = 0.22f;
        [SerializeField] private float _coinFlyDuration = 0.55f;
        [SerializeField] private float _counterRollDuration = 0.4f;
        [SerializeField] private float _progressFillDuration = 0.35f;
        [SerializeField] private Vector3 _errorShakeStrength = new Vector3(14f, 0f, 0f);
        [SerializeField] private float _errorShakeDuration = 0.3f;
        [SerializeField] private float _errorShakeFrequency = 18f;

        public float ButtonPressScale => _buttonPressScale;
        public float ButtonPressDuration => _buttonPressDuration;
        public float ButtonReleaseDuration => _buttonReleaseDuration;
        public float ButtonPunchStrength => _buttonPunchStrength;
        public float PopupDimAlpha => _popupDimAlpha;
        public float PopupDimDuration => _popupDimDuration;
        public float PopupStartScale => _popupStartScale;
        public float PopupShowDuration => _popupShowDuration;
        public float PopupHideDuration => _popupHideDuration;
        public float TabSpringDuration => _tabSpringDuration;
        public float CoinFlyDuration => _coinFlyDuration;
        public float CounterRollDuration => _counterRollDuration;
        public float ProgressFillDuration => _progressFillDuration;
        public Vector3 ErrorShakeStrength => _errorShakeStrength;
        public float ErrorShakeDuration => _errorShakeDuration;
        public float ErrorShakeFrequency => _errorShakeFrequency;
    }
}
