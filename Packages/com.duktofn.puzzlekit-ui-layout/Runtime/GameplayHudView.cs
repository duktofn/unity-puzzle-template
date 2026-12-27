using System;
using System.Collections.Generic;
using PuzzleKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class GameplayHudView : MonoBehaviour
    {
        [SerializeField] private Button _pauseButton;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private string _levelTextFormat = "Level {0}";
        [SerializeField] private GameObject _movesPillRoot;
        [SerializeField] private TMP_Text _movesText;
        [SerializeField] private Button _speedToggleButton;
        [SerializeField] private Image _speedToggleImage;
        [SerializeField] private Sprite _speedNormalSprite;
        [SerializeField] private Sprite _speedFastSprite;
        [SerializeField] private Color _speedNormalColor = Color.white;
        [SerializeField] private Color _speedFastColor = Color.white;
        [SerializeField] private BoosterOptionSlotView[] _boosterSlots;

        private bool _isFastSpeed;
        private bool _hasSpeedVisuals;
        private int _lastLevel;
        private bool _hasLevel;
        private int _lastMoves;
        private bool _hasMoves;

        public event Action PauseClicked;
        public event Action<bool> SpeedToggled;
        public event Action<string> BoosterUseRequested;
        public event Action<string> BoosterBuyRequested;

        public bool IsFastSpeed => _isFastSpeed;
        public IReadOnlyList<BoosterOptionSlotView> BoosterSlots => _boosterSlots ?? Array.Empty<BoosterOptionSlotView>();

        private void OnEnable()
        {
            if (_pauseButton != null)
            {
                _pauseButton.onClick.AddListener(HandlePauseClicked);
            }

            if (_speedToggleButton != null)
            {
                _speedToggleButton.onClick.AddListener(HandleSpeedToggleClicked);
            }

            WireBoosterSlots(true);

            if (!_hasSpeedVisuals)
            {
                ApplySpeedVisuals();
            }
        }

        private void OnDisable()
        {
            UnwireListeners();
        }

        private void OnDestroy()
        {
            UnbindBoosters();
        }

        public void SetLevel(int levelNumber)
        {
            if (_hasLevel && _lastLevel == levelNumber)
            {
                return;
            }

            _hasLevel = true;
            _lastLevel = levelNumber;

            if (_levelText != null)
            {
                string format = string.IsNullOrEmpty(_levelTextFormat) ? "Level {0}" : _levelTextFormat;
                _levelText.SetText(format, levelNumber);
            }
        }

        public void SetMovesVisible(bool visible)
        {
            if (_movesPillRoot != null)
            {
                _movesPillRoot.SetActive(visible);
            }
        }

        public void SetMoves(int movesLeft)
        {
            int normalized = movesLeft > 0 ? movesLeft : 0;
            if (_hasMoves && _lastMoves == normalized)
            {
                return;
            }

            _hasMoves = true;
            _lastMoves = normalized;

            if (_movesText != null)
            {
                _movesText.SetText("{0}", normalized);
            }
        }

        public void SetFastSpeed(bool isFast, bool notify = false)
        {
            bool changed = !_hasSpeedVisuals || _isFastSpeed != isFast;
            _isFastSpeed = isFast;

            if (changed)
            {
                ApplySpeedVisuals();
            }

            if (notify)
            {
                SpeedToggled?.Invoke(_isFastSpeed);
            }
        }

        public void BindBoosters(IInventoryService inventoryService)
        {
            if (_boosterSlots == null)
            {
                return;
            }

            for (int i = 0; i < _boosterSlots.Length; i++)
            {
                BoosterOptionSlotView slot = _boosterSlots[i];
                if (slot != null)
                {
                    slot.Bind(inventoryService);
                }
            }
        }

        public void UnbindBoosters()
        {
            if (_boosterSlots == null)
            {
                return;
            }

            for (int i = 0; i < _boosterSlots.Length; i++)
            {
                BoosterOptionSlotView slot = _boosterSlots[i];
                if (slot != null)
                {
                    slot.Unbind();
                }
            }
        }

        public void SetBoostersVisible(bool visible)
        {
            if (_boosterSlots == null)
            {
                return;
            }

            for (int i = 0; i < _boosterSlots.Length; i++)
            {
                BoosterOptionSlotView slot = _boosterSlots[i];
                if (slot != null)
                {
                    slot.gameObject.SetActive(visible);
                }
            }
        }

        private void ApplySpeedVisuals()
        {
            _hasSpeedVisuals = true;
            if (_speedToggleImage == null)
            {
                return;
            }

            Sprite targetSprite = _isFastSpeed ? _speedFastSprite : _speedNormalSprite;
            if (targetSprite != null)
            {
                _speedToggleImage.sprite = targetSprite;
            }

            _speedToggleImage.color = _isFastSpeed ? _speedFastColor : _speedNormalColor;
        }

        private void WireBoosterSlots(bool subscribe)
        {
            if (_boosterSlots == null)
            {
                return;
            }

            for (int i = 0; i < _boosterSlots.Length; i++)
            {
                BoosterOptionSlotView slot = _boosterSlots[i];
                if (slot == null)
                {
                    continue;
                }

                if (subscribe)
                {
                    slot.UseRequested += HandleBoosterUseRequested;
                    slot.BuyRequested += HandleBoosterBuyRequested;
                }
                else
                {
                    slot.UseRequested -= HandleBoosterUseRequested;
                    slot.BuyRequested -= HandleBoosterBuyRequested;
                }
            }
        }

        private void UnwireListeners()
        {
            if (_pauseButton != null)
            {
                _pauseButton.onClick.RemoveListener(HandlePauseClicked);
            }

            if (_speedToggleButton != null)
            {
                _speedToggleButton.onClick.RemoveListener(HandleSpeedToggleClicked);
            }

            WireBoosterSlots(false);
        }

        private void HandlePauseClicked()
        {
            PauseClicked?.Invoke();
        }

        private void HandleSpeedToggleClicked()
        {
            SetFastSpeed(!_isFastSpeed, notify: true);
        }

        private void HandleBoosterUseRequested(string boosterId)
        {
            BoosterUseRequested?.Invoke(boosterId);
        }

        private void HandleBoosterBuyRequested(string boosterId)
        {
            BoosterBuyRequested?.Invoke(boosterId);
        }
    }
}
