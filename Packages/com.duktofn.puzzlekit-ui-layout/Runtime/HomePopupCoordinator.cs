using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.UILayout
{
    public sealed class HomePopupCoordinator : MonoBehaviour
    {
        private const string DefaultHomeTabId = "home";

        [SerializeField] private HomeScreenView _homeScreenView;
        [SerializeField] private MainMenuNavigationView _navigationView;
        [SerializeField] private string _homeTabId = DefaultHomeTabId;
        [SerializeField] private MonoBehaviour[] _initialPopups;

        private readonly Dictionary<string, IHomePopup> _popups = new Dictionary<string, IHomePopup>(StringComparer.OrdinalIgnoreCase);

        private MonoBehaviour[] _registeredInitialPopups;
        private HomePopupQueue _popupQueue;
        private AndroidBackHandler _backHandler;
        private IDisposable _activeBackToken;
        private CancellationTokenSource _activeCts;
        private CancellationTokenSource _queueCts;
        private IHomePopup _activePopup;
        private DailyWeeklyLoginPopupView _suppressedLoginView;
        private bool _previousSuppressBack;
        private string _activePopupId;
        private bool _viewsWired;
        private bool _isOpeningOrOpen;
        private bool _isDestroyed;
        private int _openGeneration;

        public string ActivePopupId => _activePopupId;
        public bool IsPopupOpen => _isOpeningOrOpen;

        public event Action<string> PopupOpened;
        public event Action<string> PopupClosed;

        private void Awake()
        {
            EnsureInitialPopupsRegistered();
        }

        private void OnEnable()
        {
            EnsureInitialPopupsRegistered();
            WireViews(subscribe: true);
        }

        private void OnDisable()
        {
            WireViews(subscribe: false);
            CloseActiveImmediateInternal(cancelQueue: true);
        }

        private void OnDestroy()
        {
            _isDestroyed = true;
            WireViews(subscribe: false);
            CloseActiveImmediateInternal(cancelQueue: true);
            Unbind();
        }

        public void Bind(HomePopupQueue popupQueue = null, AndroidBackHandler backHandler = null)
        {
            EnsureInitialPopupsRegistered();
            if (!ReferenceEquals(_popupQueue, popupQueue))
            {
                CancelQueueProcessing();
                _popupQueue = popupQueue;
            }

            if (!ReferenceEquals(_backHandler, backHandler))
            {
                _backHandler = backHandler;
                if (_isOpeningOrOpen)
                {
                    ReleaseActiveBackToken();
                    if (_backHandler != null)
                    {
                        _activeBackToken = _backHandler.PushPopup(CloseActiveImmediate);
                    }
                }
            }
        }

        public void Unbind()
        {
            CancelQueueProcessing();
            ReleaseActiveBackToken();
            _popupQueue = null;
            _backHandler = null;
        }

        public bool RegisterPopup(IHomePopup popup)
        {
            EnsureInitialPopupsRegistered();
            if (!IsPopupValid(popup) || string.IsNullOrEmpty(popup.PopupId))
            {
                return false;
            }

            bool shouldCloseActive = _isOpeningOrOpen &&
                string.Equals(_activePopupId, popup.PopupId, StringComparison.OrdinalIgnoreCase) &&
                !ReferenceEquals(_activePopup, popup);

            _popups[popup.PopupId] = popup;

            if (shouldCloseActive)
            {
                CloseActiveImmediate();
            }

            return true;
        }

        public bool UnregisterPopup(string popupId)
        {
            EnsureInitialPopupsRegistered();
            if (string.IsNullOrEmpty(popupId) || !_popups.Remove(popupId))
            {
                return false;
            }

            if (_isOpeningOrOpen && string.Equals(_activePopupId, popupId, StringComparison.OrdinalIgnoreCase))
            {
                CloseActiveImmediate();
            }

            return true;
        }

        public bool TryGetPopup(string popupId, out IHomePopup popup)
        {
            EnsureInitialPopupsRegistered();
            if (string.IsNullOrEmpty(popupId))
            {
                popup = null;
                return false;
            }

            return _popups.TryGetValue(popupId, out popup);
        }

        public bool TryOpen(string popupId)
        {
            if (!TryPrepareOpen(popupId, fromQueue: false, default, out IHomePopup popup))
            {
                return false;
            }

            OpenPreparedPopupAsync(popup, default).Forget();
            return true;
        }

        public UniTask<bool> TryOpenAsync(string popupId, CancellationToken ct = default)
        {
            if (!TryPrepareOpen(popupId, fromQueue: false, ct, out IHomePopup popup))
            {
                return UniTask.FromResult(false);
            }

            return OpenPreparedPopupAsync(popup, ct);
        }

        public bool EnqueuePopup(string popupId)
        {
            if (_isDestroyed || _popupQueue == null || !TryGetPopup(popupId, out IHomePopup popup) || !IsPopupValid(popup))
            {
                return false;
            }

            string canonicalId = popup.PopupId;
            return _popupQueue.Enqueue(canonicalId, ct => OpenFromQueueAsync(canonicalId, ct));
        }

        public async UniTask ProcessQueueAsync(CancellationToken ct = default)
        {
            if (_isDestroyed ||
                !isActiveAndEnabled ||
                _popupQueue == null ||
                _popupQueue.IsProcessing ||
                _isOpeningOrOpen ||
                !IsOnHomeTab() ||
                ct.IsCancellationRequested)
            {
                return;
            }

            using CancellationTokenSource queueCts = new CancellationTokenSource();
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                ct,
                destroyCancellationToken,
                queueCts.Token);
            _queueCts = queueCts;

            try
            {
                await _popupQueue.ProcessAllAsync(linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(_queueCts, queueCts))
                {
                    _queueCts = null;
                }
            }
        }

        public void CloseActiveImmediate()
        {
            CloseActiveImmediateInternal(cancelQueue: false);
        }

        private void CloseActiveImmediateInternal(bool cancelQueue)
        {
            if (!_isOpeningOrOpen)
            {
                if (cancelQueue)
                {
                    CancelQueueProcessing();
                }

                return;
            }

            _openGeneration++;
            _isOpeningOrOpen = false;

            IHomePopup activePopup = _activePopup;
            string closedId = _activePopupId;
            _activePopup = null;
            _activePopupId = null;

            RestoreSuppressedBackHandler();
            ReleaseActiveBackToken();

            CancellationTokenSource activeCts = _activeCts;

            if (cancelQueue)
            {
                CancelQueueProcessing();
            }

            if (activeCts != null && ReferenceEquals(_activeCts, activeCts))
            {
                _activeCts = null;
                if (!activeCts.IsCancellationRequested)
                {
                    activeCts.Cancel();
                }
            }

            if (IsPopupValid(activePopup))
            {
                activePopup.CloseImmediate();
            }

            if (!_isDestroyed)
            {
                PopupClosed?.Invoke(closedId);
            }
        }

        private UniTask OpenFromQueueAsync(string popupId, CancellationToken ct)
        {
            if (!TryPrepareOpen(popupId, fromQueue: true, ct, out IHomePopup popup))
            {
                return UniTask.CompletedTask;
            }

            return OpenPreparedPopupAsync(popup, ct).AsUniTask();
        }

        private bool TryPrepareOpen(string popupId, bool fromQueue, CancellationToken ct, out IHomePopup popup)
        {
            if (_isDestroyed ||
                !isActiveAndEnabled ||
                ct.IsCancellationRequested ||
                _isOpeningOrOpen ||
                (_popupQueue != null && _popupQueue.IsProcessing && !fromQueue) ||
                !IsOnHomeTab() ||
                !TryGetPopup(popupId, out popup) ||
                !IsPopupValid(popup) ||
                popup.IsOpen)
            {
                popup = null;
                return false;
            }

            return true;
        }

        private async UniTask<bool> OpenPreparedPopupAsync(IHomePopup popup, CancellationToken ct)
        {
            string openedId = popup.PopupId;
            int generation = ++_openGeneration;
            _isOpeningOrOpen = true;
            _activePopup = popup;
            _activePopupId = openedId;

            using CancellationTokenSource openCts = new CancellationTokenSource();
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                ct,
                destroyCancellationToken,
                openCts.Token);
            _activeCts = openCts;

            if (_backHandler != null)
            {
                _activeBackToken = _backHandler.PushPopup(CloseActiveImmediate);
                if (popup is DailyWeeklyLoginPopupView loginView)
                {
                    _suppressedLoginView = loginView;
                    _previousSuppressBack = loginView.SuppressBackHandler;
                    loginView.SuppressBackHandler = true;
                }
            }

            try
            {
                PopupOpened?.Invoke(openedId);

                if (!linkedCts.IsCancellationRequested && _openGeneration == generation)
                {
                    await popup.ShowAsync(linkedCts.Token);
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(_activeCts, openCts))
                {
                    _activeCts = null;
                }

                if (_openGeneration == generation)
                {
                    RestoreSuppressedBackHandler();
                    ReleaseActiveBackToken();
                    _isOpeningOrOpen = false;
                    _activePopup = null;
                    _activePopupId = null;

                    if (!_isDestroyed)
                    {
                        PopupClosed?.Invoke(openedId);
                    }
                }
            }

            return true;
        }

        private void EnsureInitialPopupsRegistered()
        {
            if (ReferenceEquals(_registeredInitialPopups, _initialPopups))
            {
                return;
            }

            _registeredInitialPopups = _initialPopups;
            if (_initialPopups == null)
            {
                return;
            }

            for (int i = 0; i < _initialPopups.Length; i++)
            {
                if (_initialPopups[i] is IHomePopup popup && IsPopupValid(popup))
                {
                    RegisterPopup(popup);
                }
            }
        }

        private void WireViews(bool subscribe)
        {
            if (_viewsWired == subscribe)
            {
                return;
            }

            _viewsWired = subscribe;
            if (_homeScreenView != null)
            {
                if (subscribe)
                {
                    _homeScreenView.PopupButtonClicked += HandlePopupButtonClicked;
                }
                else
                {
                    _homeScreenView.PopupButtonClicked -= HandlePopupButtonClicked;
                }
            }

            if (_navigationView != null)
            {
                if (subscribe)
                {
                    _navigationView.TabIdChanged += HandleTabIdChanged;
                }
                else
                {
                    _navigationView.TabIdChanged -= HandleTabIdChanged;
                }
            }
        }

        private void HandlePopupButtonClicked(string popupId)
        {
            TryOpen(popupId);
        }

        private void HandleTabIdChanged(string newTabId)
        {
            if (!string.Equals(newTabId, ResolveHomeTabId(), StringComparison.OrdinalIgnoreCase))
            {
                CloseActiveImmediateInternal(cancelQueue: true);
            }
        }

        private bool IsOnHomeTab()
        {
            return _navigationView == null ||
                   string.Equals(_navigationView.ActiveTabId, ResolveHomeTabId(), StringComparison.OrdinalIgnoreCase);
        }

        private string ResolveHomeTabId()
        {
            return string.IsNullOrEmpty(_homeTabId) ? DefaultHomeTabId : _homeTabId;
        }

        private void RestoreSuppressedBackHandler()
        {
            if (_suppressedLoginView != null)
            {
                _suppressedLoginView.SuppressBackHandler = _previousSuppressBack;
                _suppressedLoginView = null;
                _previousSuppressBack = false;
            }
        }

        private void ReleaseActiveBackToken()
        {
            IDisposable token = _activeBackToken;
            _activeBackToken = null;
            token?.Dispose();
        }

        private void CancelQueueProcessing()
        {
            CancellationTokenSource queueCts = _queueCts;
            _queueCts = null;
            if (queueCts != null && !queueCts.IsCancellationRequested)
            {
                queueCts.Cancel();
            }
        }

        private static bool IsPopupValid(IHomePopup popup)
        {
            return popup != null && (!(popup is UnityEngine.Object unityObject) || unityObject != null);
        }
    }
}
