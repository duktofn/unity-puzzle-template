using System;
using PuzzleKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class BoosterOptionSlotView : MonoBehaviour
    {
        [SerializeField] private string _boosterId;
        [SerializeField] private Button _button;
        [SerializeField] private GameObject _countBadgeRoot;
        [SerializeField] private TMP_Text _countText;
        [SerializeField] private GameObject _addBadgeRoot;
        [SerializeField] private GameObject _lockedOverlay;

        private IInventoryService _inventoryService;
        private IDisposable _countSubscription;
        private int _count;
        private bool _hasCount;
        private bool _isLocked;
        private bool _hasLockedState;

        public event Action<string> UseRequested;
        public event Action<string> BuyRequested;

        public string BoosterId => _boosterId;
        public int Count => _count;
        public bool IsLocked => _isLocked;

        private void OnEnable()
        {
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClicked);
            }
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(string boosterId)
        {
            _boosterId = boosterId ?? string.Empty;
            if (_inventoryService != null)
            {
                SubscribeToInventory();
            }
        }

        public void Bind(IInventoryService inventoryService)
        {
            Unbind();
            _inventoryService = inventoryService;
            SubscribeToInventory();
        }

        public void Unbind()
        {
            if (_countSubscription != null)
            {
                _countSubscription.Dispose();
                _countSubscription = null;
            }

            _inventoryService = null;
        }

        public void SetCount(int count)
        {
            int normalized = count > 0 ? count : 0;
            if (_hasCount && _count == normalized)
            {
                return;
            }

            _hasCount = true;
            _count = normalized;
            bool hasRemaining = normalized > 0;

            if (_countBadgeRoot != null)
            {
                _countBadgeRoot.SetActive(hasRemaining);
            }
            else if (_countText != null)
            {
                _countText.gameObject.SetActive(hasRemaining);
            }

            if (_addBadgeRoot != null)
            {
                _addBadgeRoot.SetActive(!hasRemaining);
            }

            if (hasRemaining && _countText != null)
            {
                _countText.SetText("{0}", normalized);
            }
        }

        public void SetLocked(bool locked)
        {
            if (_hasLockedState && _isLocked == locked)
            {
                return;
            }

            _hasLockedState = true;
            _isLocked = locked;

            if (_lockedOverlay != null)
            {
                _lockedOverlay.SetActive(locked);
            }

            if (_button != null)
            {
                _button.interactable = !locked;
            }
        }

        private void SubscribeToInventory()
        {
            if (_countSubscription != null)
            {
                _countSubscription.Dispose();
                _countSubscription = null;
            }

            if (_inventoryService == null || string.IsNullOrEmpty(_boosterId))
            {
                SetCount(0);
                return;
            }

            IReadOnlyObservableProperty<int> observable = _inventoryService.ObserveCount(_boosterId);
            if (observable != null)
            {
                _countSubscription = observable.Subscribe(SetCount, notifyImmediately: true);
            }
            else
            {
                SetCount(_inventoryService.GetCount(_boosterId));
            }
        }

        private void HandleClicked()
        {
            if (_isLocked || string.IsNullOrEmpty(_boosterId))
            {
                return;
            }

            if (_count > 0)
            {
                UseRequested?.Invoke(_boosterId);
            }
            else
            {
                BuyRequested?.Invoke(_boosterId);
            }
        }
    }
}
