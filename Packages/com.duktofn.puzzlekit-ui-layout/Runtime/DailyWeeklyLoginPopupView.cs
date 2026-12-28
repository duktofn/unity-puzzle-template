using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PuzzleKit.UILayout
{
    public sealed class DailyWeeklyLoginPopupView : MonoBehaviour, IHomePopup
    {
        private const string StreakRecoverySource = "weekly_streak_recovery";

        [Header("Popup Shell")]
        [SerializeField] private string _popupId = HomePopupIds.LoginRewards;
        [SerializeField] private GameObject _popupRoot;
        [SerializeField] private CanvasGroup _backdropCanvasGroup;
        [SerializeField] private RectTransform _cardRect;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _backdropCloseButton;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;

        [Header("Daily Section")]
        [SerializeField] private GameObject _dailySectionRoot;
        [SerializeField] private Image _dailyRewardIcon;
        [SerializeField] private TMP_Text _dailyAmountText;
        [SerializeField] private Button _dailyClaimButton;
        [SerializeField] private GameObject _dailyClaimedMark;

        [Header("Weekly Section")]
        [SerializeField] private GameObject _weeklySectionRoot;
        [SerializeField] private WeeklyDaySlotView[] _weeklyDaySlots = new WeeklyDaySlotView[7];
        [SerializeField] private Button _weeklyClaimButton;
        [SerializeField] private Button _streakRecoveryButton;

        [Header("Reward Icons & FX")]
        [SerializeField] private Sprite _coinSprite;
        [SerializeField] private Sprite _gemSprite;
        [SerializeField] private string _coinCurrencyId = "coin";
        [SerializeField] private string _gemCurrencyId = "gem";
        [SerializeField] private CurrencyFlyAnimation _coinFlyFx;
        [SerializeField] private CurrencyFlyAnimation _gemFlyFx;
        [SerializeField] private RectTransform _coinFlyTarget;
        [SerializeField] private RectTransform _gemFlyTarget;

        private IRewardService _rewardService;
        private RewardConfig _rewardConfig;
        private AndroidBackHandler _backHandler;
        private IDisposable _backToken;
        private UniTaskCompletionSource _dismissTcs;
        private CancellationTokenSource _showCts;
        private bool _isShowingAsync;
        private bool _isClosing;
        private bool _listenersWired;
        private bool _isDestroyed;
        private int _showGeneration;
        private bool _hasLastClaimableState;
        private bool _lastClaimableState;
        private long _lastDailyAmount;
        private bool _hasLastDailyAmount;

        internal bool SuppressBackHandler;

        public event Action<IReadOnlyList<RewardGrant>> DailyClaimed;
        public event Action<IReadOnlyList<RewardGrant>> WeeklyClaimed;
        public event Action StreakRecovered;
        public event Action<bool> ClaimableStateChanged;
        public event Action Closed;

        public string PopupId => string.IsNullOrEmpty(_popupId) ? HomePopupIds.LoginRewards : _popupId;
        public bool IsOpen { get; private set; }

        public bool HasClaimableReward =>
            _rewardService != null &&
            ((_rewardService.IsDailyEnabled && _rewardService.CanClaimDaily) ||
             (_rewardService.IsWeeklyEnabled && _rewardService.CanClaimWeekly));

        private void Awake()
        {
            WireListeners(true);
        }

        private void OnDisable()
        {
            CloseImmediateInternal(allowDeactivateSelf: false);
        }

        private void OnDestroy()
        {
            _isDestroyed = true;
            WireListeners(false);
            CloseImmediateInternal(allowDeactivateSelf: false);
        }

        public void Bind(IRewardService rewardService, RewardConfig rewardConfig, AndroidBackHandler backHandler = null)
        {
            _rewardService = rewardService;
            _rewardConfig = rewardConfig;

            if (!ReferenceEquals(_backHandler, backHandler))
            {
                _backHandler = backHandler;
                if (IsOpen && !_isClosing)
                {
                    ReleaseBackToken();
                    RegisterBackHandler();
                }
            }

            Refresh();
        }

        public void Unbind()
        {
            ReleaseBackToken();
            _rewardService = null;
            _rewardConfig = null;
            _backHandler = null;
            _hasLastClaimableState = false;
            _hasLastDailyAmount = false;

            if (_weeklyDaySlots != null)
            {
                for (int i = 0; i < _weeklyDaySlots.Length; i++)
                {
                    _weeklyDaySlots[i]?.ResetCache();
                }
            }
        }

        public void Refresh()
        {
            if (_isDestroyed)
            {
                return;
            }

            RefreshVisuals();
            NotifyClaimableStateChanged();
        }

        public void Show()
        {
            if (_isDestroyed || IsOpen || _isShowingAsync)
            {
                return;
            }

            _showGeneration++;
            WireListeners(true);
            IsOpen = true;
            _isClosing = false;

            SetPopupRootActive(true);
            Refresh();

            if (_isDestroyed || !IsOpen)
            {
                return;
            }

            RegisterBackHandler();
            StopTransitionTweens();
            UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
        }

        public void CloseImmediate()
        {
            CloseImmediateInternal(allowDeactivateSelf: true);
        }

        public void Hide()
        {
            if (_isDestroyed || !IsOpen)
            {
                return;
            }

            if (_isShowingAsync)
            {
                RequestDismiss();
                return;
            }

            CloseImmediateInternal(allowDeactivateSelf: true);
        }

        public async UniTask ShowAsync(CancellationToken ct)
        {
            if (_isDestroyed || IsOpen || _isShowingAsync || ct.IsCancellationRequested)
            {
                return;
            }

            int generation = ++_showGeneration;
            WireListeners(true);
            IsOpen = true;
            _isShowingAsync = true;
            _isClosing = false;
            UniTaskCompletionSource dismissTcs = new UniTaskCompletionSource();
            _dismissTcs = dismissTcs;

            using CancellationTokenSource showCts = new CancellationTokenSource();
            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                ct,
                destroyCancellationToken,
                showCts.Token);
            _showCts = showCts;
            CancellationToken linkedCt = linkedCts.Token;
            bool playedShow = false;

            try
            {
                SetPopupRootActive(true);
                Refresh();

                if (_showGeneration == generation && !_isClosing && !linkedCt.IsCancellationRequested)
                {
                    RegisterBackHandler();
                    StopTransitionTweens();
                    playedShow = true;
                    Tween showTween = UILayoutHelpers.PlayPopupShowOrSnap(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
                    if (showTween.isAlive)
                    {
                        await showTween.SetCancellationToken(linkedCt, TweenSettings.CancellationMode.Stop);
                    }
                }

                if (_showGeneration == generation && !_isClosing && !linkedCt.IsCancellationRequested)
                {
                    using (linkedCt.Register(static state => ((UniTaskCompletionSource)state).TrySetCanceled(), dismissTcs))
                    {
                        await dismissTcs.Task;
                    }
                }

                if (_showGeneration == generation && playedShow && !linkedCt.IsCancellationRequested)
                {
                    ReleaseBackToken();
                    StopTransitionTweens();
                    SetBackdropBlocksRaycasts(false);
                    Tween hideTween = UIGameFeelPlayer.PlayPopupHide(_cardRect, _backdropCanvasGroup, _gameFeelPreset);
                    if (hideTween.isAlive)
                    {
                        await hideTween.SetCancellationToken(linkedCt, TweenSettings.CancellationMode.Stop);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (ReferenceEquals(_showCts, showCts))
                {
                    _showCts = null;
                }

                if (ReferenceEquals(_dismissTcs, dismissTcs))
                {
                    _dismissTcs = null;
                }

                if (_showGeneration == generation)
                {
                    ReleaseBackToken();
                    _isShowingAsync = false;
                    _isClosing = false;
                    IsOpen = false;

                    if (!_isDestroyed)
                    {
                        StopTransitionTweens();
                        SetBackdropBlocksRaycasts(false);
                        SetPopupRootActive(false);
                        Closed?.Invoke();
                    }
                }
            }
        }

        private void CloseImmediateInternal(bool allowDeactivateSelf)
        {
            if (!IsOpen && !_isShowingAsync)
            {
                return;
            }

            _showGeneration++;
            _isShowingAsync = false;
            _isClosing = false;
            IsOpen = false;

            ReleaseBackToken();
            StopTransitionTweens();
            SetBackdropBlocksRaycasts(false);

            CancellationTokenSource showCts = _showCts;
            _showCts = null;
            if (showCts != null && !showCts.IsCancellationRequested)
            {
                showCts.Cancel();
            }

            UniTaskCompletionSource pendingDismiss = _dismissTcs;
            _dismissTcs = null;
            pendingDismiss?.TrySetCanceled();

            if (!_isDestroyed)
            {
                GameObject target = _popupRoot != null ? _popupRoot : gameObject;
                if (allowDeactivateSelf || target != gameObject)
                {
                    SetPopupRootActive(false);
                }

                Closed?.Invoke();
            }
        }

        private void WireListeners(bool subscribe)
        {
            if (_listenersWired == subscribe)
            {
                return;
            }

            _listenersWired = subscribe;
            UILayoutHelpers.WireButton(_closeButton, Hide, subscribe);
            UILayoutHelpers.WireButton(_backdropCloseButton, Hide, subscribe);
            UILayoutHelpers.WireButton(_dailyClaimButton, OnDailyClaimClicked, subscribe);
            UILayoutHelpers.WireButton(_weeklyClaimButton, OnWeeklyClaimClicked, subscribe);
            UILayoutHelpers.WireButton(_streakRecoveryButton, OnStreakRecoveryClicked, subscribe);
        }

        private void RequestDismiss()
        {
            if (_isClosing)
            {
                return;
            }

            _isClosing = true;
            ReleaseBackToken();
            StopTransitionTweens();
            SetBackdropBlocksRaycasts(false);
            _dismissTcs?.TrySetResult();
        }

        private void RegisterBackHandler()
        {
            if (!SuppressBackHandler && _backHandler != null && _backToken == null)
            {
                _backToken = _backHandler.PushPopup(Hide);
            }
        }

        private void ReleaseBackToken()
        {
            IDisposable token = _backToken;
            _backToken = null;
            token?.Dispose();
        }

        private void SetPopupRootActive(bool active)
        {
            GameObject target = _popupRoot != null ? _popupRoot : gameObject;
            if (target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        private void SetBackdropBlocksRaycasts(bool blocksRaycasts)
        {
            if (_backdropCanvasGroup != null)
            {
                _backdropCanvasGroup.blocksRaycasts = blocksRaycasts;
            }
        }

        private void StopTransitionTweens()
        {
            if (_cardRect != null)
            {
                Tween.StopAll(_cardRect);
            }

            if (_backdropCanvasGroup != null)
            {
                Tween.StopAll(_backdropCanvasGroup);
            }
        }

        private void RefreshVisuals()
        {
            RefreshDailySection();
            RefreshWeeklySection();
        }

        private void NotifyClaimableStateChanged()
        {
            bool claimable = HasClaimableReward;
            if (!_hasLastClaimableState || _lastClaimableState != claimable)
            {
                _hasLastClaimableState = true;
                _lastClaimableState = claimable;
                ClaimableStateChanged?.Invoke(claimable);
            }
        }

        private void RefreshDailySection()
        {
            bool dailyEnabled = _rewardService != null
                ? _rewardService.IsDailyEnabled
                : _rewardConfig != null && _rewardConfig.DailyEnabled;

            if (_dailySectionRoot != null)
            {
                _dailySectionRoot.SetActive(dailyEnabled);
            }

            if (!dailyEnabled)
            {
                return;
            }

            Sprite icon = null;
            long amount = 0;
            if (_rewardConfig != null && TryGetPrimaryGrant(_rewardConfig.DailyRewards, out RewardGrant primaryGrant))
            {
                icon = ResolveSprite(primaryGrant.targetId);
                amount = primaryGrant.amount;
            }

            if (_dailyRewardIcon != null && icon != null)
            {
                _dailyRewardIcon.sprite = icon;
            }

            if (_dailyAmountText != null && (!_hasLastDailyAmount || _lastDailyAmount != amount))
            {
                _lastDailyAmount = amount;
                _hasLastDailyAmount = true;
                UILayoutHelpers.SetLongText(_dailyAmountText, amount);
            }

            bool canClaimDaily = _rewardService != null && _rewardService.CanClaimDaily;
            if (_dailyClaimButton != null)
            {
                _dailyClaimButton.interactable = canClaimDaily;
            }

            if (_dailyClaimedMark != null)
            {
                _dailyClaimedMark.SetActive(_rewardService != null && !canClaimDaily);
            }
        }

        private void RefreshWeeklySection()
        {
            bool weeklyEnabled = _rewardService != null
                ? _rewardService.IsWeeklyEnabled
                : _rewardConfig != null &&
                  _rewardConfig.WeeklyEnabled &&
                  _rewardConfig.WeeklyDays != null &&
                  _rewardConfig.WeeklyDays.Count > 0;

            if (_weeklySectionRoot != null)
            {
                _weeklySectionRoot.SetActive(weeklyEnabled);
            }

            if (!weeklyEnabled)
            {
                return;
            }

            bool canClaimWeekly = _rewardService != null && _rewardService.CanClaimWeekly;
            bool canRecover = _rewardService != null && _rewardService.CanRecoverWeeklyStreak;
            IReadOnlyList<WeeklyDayReward> weeklyDays = _rewardConfig != null ? _rewardConfig.WeeklyDays : null;
            int slotCount = _weeklyDaySlots != null ? _weeklyDaySlots.Length : 0;
            int configCount = weeklyDays != null ? weeklyDays.Count : 0;
            int cycleDays = configCount > 0 ? configCount : slotCount;

            ComputeWeeklySlotState(
                _rewardService != null ? _rewardService.WeeklyStreakDay : 0,
                canClaimWeekly,
                cycleDays,
                slotCount,
                out int claimedCount,
                out int currentSlotIndex);

            for (int i = 0; i < slotCount; i++)
            {
                WeeklyDaySlotView slot = _weeklyDaySlots[i];
                if (slot == null)
                {
                    continue;
                }

                bool slotVisible = configCount == 0 || i < configCount;
                if (slot.Root != null)
                {
                    slot.Root.gameObject.SetActive(slotVisible);
                }

                if (!slotVisible)
                {
                    continue;
                }

                Sprite icon = null;
                long amount = 0;
                WeeklyDayReward dayReward = ResolveWeeklyDayReward(weeklyDays, i);
                if (dayReward != null && TryGetPrimaryGrant(dayReward.grants, out RewardGrant primaryGrant))
                {
                    icon = ResolveSprite(primaryGrant.targetId);
                    amount = primaryGrant.amount;
                }

                slot.Apply(icon, amount, i < claimedCount, i == currentSlotIndex);
            }

            if (_weeklyClaimButton != null)
            {
                _weeklyClaimButton.interactable = canClaimWeekly;
            }

            if (_streakRecoveryButton != null)
            {
                _streakRecoveryButton.gameObject.SetActive(canRecover);
                _streakRecoveryButton.interactable = canRecover;
            }
        }

        private void OnDailyClaimClicked()
        {
            if (!IsOpen || _isClosing || _rewardService == null)
            {
                return;
            }

            IReadOnlyList<RewardGrant> grants = _rewardService.ClaimDaily();
            RefreshVisuals();
            if (grants != null && grants.Count > 0)
            {
                PlayGrantFlyFx(grants, _dailyClaimButton != null ? _dailyClaimButton.transform : null);
                DailyClaimed?.Invoke(grants);
            }

            NotifyClaimableStateChanged();
        }

        private void OnWeeklyClaimClicked()
        {
            if (!IsOpen || _isClosing || _rewardService == null)
            {
                return;
            }

            Transform fxSource = ResolveCurrentWeeklyFxSource();
            IReadOnlyList<RewardGrant> grants = _rewardService.ClaimWeekly();
            RefreshVisuals();
            if (grants != null && grants.Count > 0)
            {
                PlayGrantFlyFx(grants, fxSource);
                WeeklyClaimed?.Invoke(grants);
            }

            NotifyClaimableStateChanged();
        }

        private void OnStreakRecoveryClicked()
        {
            if (!IsOpen || _isClosing || _rewardService == null)
            {
                return;
            }

            bool recovered = _rewardService.TryRecoverWeeklyStreak(StreakRecoverySource);
            RefreshVisuals();
            if (recovered)
            {
                StreakRecovered?.Invoke();
            }

            NotifyClaimableStateChanged();
        }

        private Transform ResolveCurrentWeeklyFxSource()
        {
            int slotCount = _weeklyDaySlots != null ? _weeklyDaySlots.Length : 0;
            IReadOnlyList<WeeklyDayReward> weeklyDays = _rewardConfig != null ? _rewardConfig.WeeklyDays : null;
            int configCount = weeklyDays != null ? weeklyDays.Count : 0;
            int cycleDays = configCount > 0 ? configCount : slotCount;

            ComputeWeeklySlotState(
                _rewardService.WeeklyStreakDay,
                _rewardService.CanClaimWeekly,
                cycleDays,
                slotCount,
                out _,
                out int currentSlotIndex);

            if (currentSlotIndex >= 0 &&
                currentSlotIndex < slotCount &&
                _weeklyDaySlots[currentSlotIndex] != null &&
                _weeklyDaySlots[currentSlotIndex].Root != null)
            {
                return _weeklyDaySlots[currentSlotIndex].Root;
            }

            return _weeklyClaimButton != null ? _weeklyClaimButton.transform : null;
        }

        private void PlayGrantFlyFx(IReadOnlyList<RewardGrant> grants, Transform source)
        {
            bool playedCoin = false;
            bool playedGem = false;

            for (int i = 0; i < grants.Count; i++)
            {
                RewardGrant grant = grants[i];
                if (!grant.isCurrency || grant.amount <= 0 || string.IsNullOrEmpty(grant.targetId))
                {
                    continue;
                }

                if (!playedCoin &&
                    !string.IsNullOrEmpty(_coinCurrencyId) &&
                    string.Equals(grant.targetId, _coinCurrencyId, StringComparison.OrdinalIgnoreCase))
                {
                    playedCoin = true;
                    TryPlayFlyFx(_coinFlyFx, source, _coinFlyTarget);
                }
                else if (!playedGem &&
                         !string.IsNullOrEmpty(_gemCurrencyId) &&
                         string.Equals(grant.targetId, _gemCurrencyId, StringComparison.OrdinalIgnoreCase))
                {
                    playedGem = true;
                    TryPlayFlyFx(_gemFlyFx, source, _gemFlyTarget);
                }
            }
        }

        private static void TryPlayFlyFx(CurrencyFlyAnimation fx, Transform source, RectTransform target)
        {
            if (fx == null)
            {
                return;
            }

            fx.PlayFromTransform(source, target);
        }

        private Sprite ResolveSprite(string targetId)
        {
            if (string.IsNullOrEmpty(targetId))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(_coinCurrencyId) &&
                string.Equals(targetId, _coinCurrencyId, StringComparison.OrdinalIgnoreCase))
            {
                return _coinSprite;
            }

            if (!string.IsNullOrEmpty(_gemCurrencyId) &&
                string.Equals(targetId, _gemCurrencyId, StringComparison.OrdinalIgnoreCase))
            {
                return _gemSprite;
            }

            return null;
        }

        private static bool TryGetPrimaryGrant(IReadOnlyList<RewardGrant> grants, out RewardGrant primaryGrant)
        {
            if (grants != null)
            {
                for (int i = 0; i < grants.Count; i++)
                {
                    if (grants[i].amount > 0)
                    {
                        primaryGrant = grants[i];
                        return true;
                    }
                }
            }

            primaryGrant = default;
            return false;
        }

        private static WeeklyDayReward ResolveWeeklyDayReward(IReadOnlyList<WeeklyDayReward> weeklyDays, int slotIndex)
        {
            if (weeklyDays == null || weeklyDays.Count == 0)
            {
                return null;
            }

            int dayNumber = slotIndex + 1;
            for (int i = 0; i < weeklyDays.Count; i++)
            {
                WeeklyDayReward entry = weeklyDays[i];
                if (entry != null && entry.dayNumber == dayNumber)
                {
                    return entry;
                }
            }

            return slotIndex < weeklyDays.Count ? weeklyDays[slotIndex] : null;
        }

        private static void ComputeWeeklySlotState(
            int streakDay,
            bool canClaimWeekly,
            int cycleDays,
            int slotCount,
            out int claimedCount,
            out int currentSlotIndex)
        {
            if (slotCount <= 0 || cycleDays <= 0)
            {
                claimedCount = 0;
                currentSlotIndex = -1;
                return;
            }

            if (canClaimWeekly)
            {
                int completed = streakDay <= 0 ? 0 : streakDay % cycleDays;
                claimedCount = Math.Clamp(completed, 0, slotCount);
                currentSlotIndex = completed < slotCount ? completed : -1;
                return;
            }

            if (streakDay <= 0)
            {
                claimedCount = 0;
                currentSlotIndex = -1;
                return;
            }

            int remainder = streakDay % cycleDays;
            int completedDays = remainder == 0 ? cycleDays : remainder;
            claimedCount = Math.Clamp(completedDays, 0, slotCount);
            currentSlotIndex = -1;
        }
    }
}
