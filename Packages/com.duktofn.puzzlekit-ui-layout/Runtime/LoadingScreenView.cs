using PrimeTween;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class LoadingScreenView : MonoBehaviour
    {
        private const float DefaultProgressDuration = 0.35f;

        [SerializeField] private Image _progressFillImage;
        [SerializeField] private TMP_Text _percentText;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private float _currentProgress;
        private float _targetProgress;
        private int _displayedPercent = -1;
        private Tween _progressTween;

        public void SetProgress(float normalizedProgress, bool animate = true)
        {
            float clamped = float.IsNaN(normalizedProgress) ? 0f : Mathf.Clamp01(normalizedProgress);
            if (animate && _progressTween.isAlive && Mathf.Approximately(_targetProgress, clamped))
            {
                return;
            }

            _targetProgress = clamped;
            _progressTween.Stop();

            if (_displayedPercent >= 0 && Mathf.Approximately(_currentProgress, clamped))
            {
                return;
            }

            float duration = _gameFeelPreset != null ? _gameFeelPreset.ProgressFillDuration : DefaultProgressDuration;
            if (!animate || !isActiveAndEnabled || duration <= 0f || Mathf.Approximately(_currentProgress, clamped))
            {
                ApplyProgressValue(clamped);
                return;
            }

            if (_displayedPercent < 0)
            {
                ApplyProgressValue(_currentProgress);
            }

            _progressTween = Tween.Custom(
                this,
                _currentProgress,
                clamped,
                duration,
                static (view, value) => view.ApplyProgressValue(value),
                Ease.OutCubic,
                useUnscaledTime: true);
        }

        public void SetProgressImmediate(float normalizedProgress)
        {
            SetProgress(normalizedProgress, animate: false);
        }

        public void Show()
        {
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_progressTween.isAlive)
            {
                _progressTween.Stop();
                ApplyProgressValue(_targetProgress);
            }
        }

        private void ApplyProgressValue(float value)
        {
            float clamped = Mathf.Clamp01(value);
            _currentProgress = clamped;

            if (_progressFillImage != null)
            {
                _progressFillImage.fillAmount = clamped;
            }

            int percent = Mathf.Clamp(Mathf.RoundToInt(clamped * 100f), 0, 100);
            if (percent == _displayedPercent)
            {
                return;
            }

            _displayedPercent = percent;
            if (_percentText != null)
            {
                _percentText.SetText("{0}%", percent);
            }
        }
    }
}
