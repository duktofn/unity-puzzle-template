using System;
using PrimeTween;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class TopHudBarView : MonoBehaviour
    {
        [SerializeField] private Button _profileButton;
        [SerializeField] private RectTransform _coinPillRect;
        [SerializeField] private TMP_Text _coinText;
        [SerializeField] private Button _addCoinButton;
        [SerializeField] private RectTransform _secondaryPillRect;
        [SerializeField] private TMP_Text _secondaryText;
        [SerializeField] private Button _addSecondaryButton;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        private CurrencyCounter _primaryCounter;
        private CurrencyCounter _secondaryCounter;

        public RectTransform CoinPillRect => _coinPillRect;
        public RectTransform SecondaryPillRect => _secondaryPillRect;

        public event Action ProfileClicked;
        public event Action AddCoinClicked;
        public event Action AddSecondaryClicked;

        private void OnEnable()
        {
            WireButtons(subscribe: true);
        }

        private void OnDisable()
        {
            WireButtons(subscribe: false);
            StopRollTweens();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(IEconomyService economyService, string primaryCurrencyId = "coin", string secondaryCurrencyId = "gem")
        {
            Unbind();
            if (economyService == null)
            {
                return;
            }

            EnsureCounters();
            _primaryCounter.Bind(economyService, primaryCurrencyId);
            _secondaryCounter.Bind(economyService, secondaryCurrencyId);
        }

        public void Unbind()
        {
            _primaryCounter?.Unbind();
            _secondaryCounter?.Unbind();
        }

        public void SetBalances(long primary, long secondary, bool animate = false)
        {
            EnsureCounters();
            _primaryCounter.SetValue(primary, animate);
            _secondaryCounter.SetValue(secondary, animate);
        }

        private void EnsureCounters()
        {
            _primaryCounter ??= new CurrencyCounter(this, isPrimary: true);
            _secondaryCounter ??= new CurrencyCounter(this, isPrimary: false);
        }

        private void WireButtons(bool subscribe)
        {
            UILayoutHelpers.WireButton(_profileButton, HandleProfileClicked, subscribe);
            UILayoutHelpers.WireButton(_addCoinButton, HandleAddCoinClicked, subscribe);
            UILayoutHelpers.WireButton(_addSecondaryButton, HandleAddSecondaryClicked, subscribe);
        }

        private void StopRollTweens()
        {
            _primaryCounter?.StopAndSnap();
            _secondaryCounter?.StopAndSnap();
        }

        private void HandleProfileClicked()
        {
            ProfileClicked?.Invoke();
        }

        private void HandleAddCoinClicked()
        {
            AddCoinClicked?.Invoke();
        }

        private void HandleAddSecondaryClicked()
        {
            AddSecondaryClicked?.Invoke();
        }

        private sealed class CurrencyCounter
        {
            private readonly TopHudBarView _owner;
            private readonly bool _isPrimary;
            private readonly Action<long> _applyCallback;
            private readonly Action<long> _changedCallback;
            private IDisposable _subscription;
            private Tween _rollTween;
            private long _displayed;
            private long _target;
            private bool _hasDisplayed;

            public CurrencyCounter(TopHudBarView owner, bool isPrimary)
            {
                _owner = owner;
                _isPrimary = isPrimary;
                _applyCallback = ApplyValue;
                _changedCallback = HandleBalanceChanged;
            }

            public void Bind(IEconomyService economyService, string currencyId)
            {
                if (string.IsNullOrEmpty(currencyId))
                {
                    return;
                }

                IReadOnlyObservableProperty<long> observable = economyService.ObserveBalance(currencyId);
                if (observable == null)
                {
                    return;
                }

                SetValue(observable.Value, animate: false);
                _subscription = observable.Subscribe(_changedCallback, notifyImmediately: false);
            }

            public void Unbind()
            {
                _subscription?.Dispose();
                _subscription = null;
                StopAndSnap();
            }

            public void SetValue(long value, bool animate)
            {
                if (animate && _rollTween.isAlive && _target == value)
                {
                    return;
                }

                _target = value;
                _rollTween.Stop();

                UIGameFeelPreset preset = _owner._gameFeelPreset;
                if (!animate ||
                    !_owner.isActiveAndEnabled ||
                    preset == null ||
                    preset.CounterRollDuration <= 0f ||
                    !_hasDisplayed ||
                    _displayed == value)
                {
                    ApplyValue(value);
                    return;
                }

                _rollTween = UIGameFeelPlayer.PlayCounterRoll(_owner, _displayed, value, preset, _applyCallback);
            }

            public void StopAndSnap()
            {
                if (!_rollTween.isAlive)
                {
                    return;
                }

                _rollTween.Stop();
                ApplyValue(_target);
            }

            private void HandleBalanceChanged(long balance)
            {
                SetValue(balance, animate: true);
            }

            private void ApplyValue(long value)
            {
                if (_hasDisplayed && _displayed == value)
                {
                    return;
                }

                _hasDisplayed = true;
                _displayed = value;
                TMP_Text target = _isPrimary ? _owner._coinText : _owner._secondaryText;
                UILayoutHelpers.SetLongText(target, value);
            }
        }
    }
}
