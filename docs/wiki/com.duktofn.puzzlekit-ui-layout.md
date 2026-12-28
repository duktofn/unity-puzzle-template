# PuzzleKit UI Layout (`com.duktofn.puzzlekit-ui-layout`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-ui-layout.md)

**Version:** `0.2.0` · **Tag:** `com.duktofn.puzzlekit-ui-layout@0.2.0` · **Namespace:** `PuzzleKit.UILayout` · **Unity:** `6000.7` (6.7 LTS)

Portrait (`1080x2340`) casual puzzle UI layouts, extensible bottom-tab navigation, Home popup orchestration, gameplay HUD/end-flow views, and a 1-click starter prefab & preview scene builder.

---

## Install

Add the PrimeTween scoped registry and required peer packages to `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM / npmjs (PrimeTween)",
      "url": "https://registry.npmjs.org",
      "scopes": ["com.kyrylokuzyk"]
    }
  ],
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.kyrylokuzyk.primetween": "1.5.3",
    "com.unity.ugui": "2.7.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#com.duktofn.puzzlekit-game-feel@0.3.1",
    "com.duktofn.puzzlekit-ui-layout": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-ui-layout#com.duktofn.puzzlekit-ui-layout@0.2.0"
  }
}
```

---

## Quickstart: Build Starter Prefabs & Preview Scene

Run the menu command in Unity:

**Tools > PuzzleKit > UI Layout > Build UI Layout Prefabs & Preview Scene** (`UILayoutBuilder.BuildDefaultAssets`)

This generates everything under `Assets/Starter/UILayout/` (`UILayoutBuilder.DefaultOutputFolder`):

- `Sprites/RoundedRect.png`, `Sprites/RoundedPill.png`, `Sprites/Circle.png` — procedural placeholder UI sprites.
- `Prefabs/LoadingScreen.prefab` — `LoadingScreenView`.
- `Prefabs/MainMenuLayout.prefab` — `TopHudBarView`, `MainMenuNavigationView`, `HomeScreenView`, `SettingsTabView`, `DailyWeeklyLoginPopupView`, `HomePopupCoordinator`, and `CoinFlyFx` / `GemFlyFx` (`CurrencyFlyAnimation` hosted under `ContentRoot` outside the popup root).
- `Prefabs/GameplayHudLayout.prefab` — `GameplayHudView`, 3× `BoosterOptionSlotView`, `LevelDifficultyIntroView`, `GameplayPausePopupView`, `WinPopupView`, `LosePopupView`.
- `UILayoutPreview.unity` — ready-to-preview portrait scene (`MainMenuLayout` active; `LoadingScreen` and `GameplayHudLayout` inactive for quick toggling).

Every prefab uses `ScreenSpaceOverlay`, `CanvasScaler` (`ScaleWithScreenSize`, `1080x2340`, `Expand`), `SafeAreaFitter`, and `ResponsiveWidthFitter` (`MaxWidth = 1120`), and auto-wires `Assets/Starter/Configs/UIGameFeelPreset.asset` if present. For custom output paths under `Assets/`, call `UILayoutBuilder.BuildIntoFolder(string outputAssetFolder, bool createPreviewScene = true)`.

---

## Art & Text Invariant

> [!IMPORTANT]
> **All static UI labels are `UnityEngine.UI.Image` sprites — never `TMP_Text`.**
>
> `TMP_Text` is strictly reserved for **dynamic real-time numbers / level strings** and the **Settings language `TMP_Dropdown` (`captionText`, `itemText`)**. Swap the placeholder `*LabelImage` / `*TitleImage` sprites with your game's painted or localized art assets.

Verified allowed `TMP_Text` instances (enforced by `UILayoutBuilderEditModeTests.AllPrefabs_ContainZeroStaticTmpTexts`):

- `LoadingScreen.prefab`: `LoadingScreenView._percentText`
- `MainMenuLayout.prefab`: `TopHudBarView._coinText`, `_secondaryText`, `HomeScreenView._playLevelText`, `SettingsTabView._languageDropdown` (`captionText`, `itemText`), `DailyWeeklyLoginPopupView._dailyAmountText`, `WeeklyDaySlotView[0..6].AmountText`
- `GameplayHudLayout.prefab`: `GameplayHudView._levelText`, `_movesText`, `BoosterOptionSlotView[0..2]._countText`, `WinPopupView._adRewardAmountText`, `_baseRewardAmountText`, `LosePopupView._payCostText`

Numeric updates use allocation-free `TMP_Text.SetText(...)` / `stackalloc char[24]` formatting.

---

## Screen-by-Screen Reference

| Screen / Component | Prefab | Key Methods & Properties | Events |
|---|---|---|---|
| `LoadingScreenView` | `LoadingScreen` | `SetProgress(float normalizedProgress, bool animate = true)`, `SetProgressImmediate(float)`, `Show()`, `Hide()` | — |
| `TopHudBarView` | `MainMenuLayout` | `Bind(IEconomyService, string primaryCurrencyId = "coin", string secondaryCurrencyId = "gem")`, `Unbind()`, `SetBalances(long, long, bool animate = false)`, `CoinPillRect`, `SecondaryPillRect` | `ProfileClicked`, `AddCoinClicked`, `AddSecondaryClicked` |
| `MainMenuNavigationView` (`TabEntry`, `MainMenuTab`) | `MainMenuLayout` | `SelectTab(string tabId, bool animate = true)`, `SelectTab(MainMenuTab, bool animate = true)`, `SetTabVisible(string tabId, bool visible, bool animate = false)`, `IsTabVisible(string)`, `ActiveTabId`, `ActiveTab`, `TabCount`, `Tabs`, `ToTabId(MainMenuTab)`, `TryToDefaultTab(string, out MainMenuTab)` | `TabIdChanged` (`Action<string>`), `TabChanged` (`Action<MainMenuTab>`) |
| `HomeScreenView` (`HomePopupButtonSlot`, `HomePopupIds`) | `MainMenuLayout` | `SetLevel(int)`, `SetPopupButtonVisible(string, bool)`, `SetPopupBadgeVisible(string, bool)`, `IsPopupButtonVisible(string)`, `IsPopupBadgeVisible(string)`, `RefreshRailScrolling()`, `PlayButtonRect`, `PopupButtons` | `PlayClicked`, `PopupButtonClicked` (`Action<string>`) |
| `SettingsTabView` | `MainMenuLayout` | `Bind(IAudioService, IHapticService, ILocalizationService, IConsentService = null)`, `Unbind()`, `Refresh()` — wires SFX/Music toggles & sliders, Haptics toggle, `TMP_Dropdown` locale selector, and conditional Privacy button (`RequiresPrivacyOptions`) | — |
| `DailyWeeklyLoginPopupView` (`WeeklyDaySlotView`, `IHomePopup`) | `MainMenuLayout` | `Bind(IRewardService, RewardConfig, AndroidBackHandler = null)`, `Unbind()`, `Refresh()`, `Show()`, `ShowAsync(CancellationToken)`, `Hide()`, `CloseImmediate()`, `PopupId`, `IsOpen`, `HasClaimableReward` — Daily card + 3×2 Weekly grid (D1–D6) + tall D7 card + Streak Recovery + currency fly FX | `DailyClaimed`, `WeeklyClaimed`, `StreakRecovered`, `ClaimableStateChanged`, `Closed` |
| `HomePopupCoordinator` | `MainMenuLayout` | `Bind(HomePopupQueue = null, AndroidBackHandler = null)`, `Unbind()`, `RegisterPopup(IHomePopup)`, `UnregisterPopup(string)`, `TryGetPopup(string, out IHomePopup)`, `TryOpen(string)`, `TryOpenAsync(string, CancellationToken = default)`, `EnqueuePopup(string)`, `ProcessQueueAsync(CancellationToken = default)`, `CloseActiveImmediate()`, `ActivePopupId`, `IsPopupOpen` | `PopupOpened`, `PopupClosed` |
| `GameplayHudView` + `BoosterOptionSlotView` | `GameplayHudLayout` | HUD: `SetLevel(int)`, `SetMovesVisible(bool)`, `SetMoves(int)`, `SetFastSpeed(bool, bool notify = false)`, `BindBoosters(IInventoryService)`, `UnbindBoosters()`, `SetBoostersVisible(bool)`, `IsFastSpeed`, `BoosterSlots`. Slot: `Configure(string)`, `Bind(IInventoryService)`, `Unbind()`, `SetCount(int)`, `SetLocked(bool)`, `BoosterId`, `Count`, `IsLocked`. Center board area has zero blocking raycast targets. | HUD: `PauseClicked`, `SpeedToggled`, `BoosterUseRequested`, `BoosterBuyRequested`. Slot: `UseRequested`, `BuyRequested` |
| `LevelDifficultyIntroView` (`LevelDifficultyTier`) | `GameplayHudLayout` | `static ResolveTier(int difficulty)` (`<=0` `Normal`, `1` `Easy`, `2` `Hard`, `>=3` `SuperHard`), `PlayIntroAsync(LevelDifficultyTier, CancellationToken)`, `IsShowing`. `Normal` returns immediately; tap backdrop skips hold phase. | — |
| `GameplayPausePopupView` | `GameplayHudLayout` | `Bind(IAudioService, IHapticService, AndroidBackHandler = null)`, `Unbind()`, `Refresh()`, `Show()`, `Hide()`, `IsOpen` — SFX/Music/Haptics + Restart/Home/Close | `Resumed`, `RestartRequested`, `HomeRequested` |
| `WinPopupView` | `GameplayHudLayout` | 2-phase Reward → Navigation: `Show(long baseReward, long adReward, bool isAdAvailable = true)`, `SetAdRewardAvailable(bool)`, `SetRewardInteractionEnabled(bool)`, `RevealNavigation()`, `Hide()`, `IsOpen`, `IsNavigationPhase`, `VfxAnchor` | `AdRewardRequested`, `BaseRewardClaimed`, `NextLevelClicked`, `HomeClicked` |
| `LosePopupView` | `GameplayHudLayout` | 2-phase Revive → Navigation: `ShowReviveOffer(long paidCost, bool canAffordPaid, bool isAdAvailable)`, `ShowFinalLose()`, `SetReviveOptionsState(bool, bool)`, `SetReviveInteractionEnabled(bool)`, `PlayPaidErrorFeedback()`, `Hide()`, `IsOpen`, `IsRevivePhase` | `PaidReviveRequested`, `AdReviveRequested`, `ReviveDeclined`, `RetryClicked`, `HomeClicked` |

---

## How-To 1: Adding & Toggling Bottom Navigation Tabs

`MainMenuLayout.prefab` ships 3 default `TabEntry` entries wired on `TabViewport` (`MainMenuNavigationView`):

- `"shop"` (`MainMenuNavigationView.ShopTabId`) — `ShopPanel` is intentionally empty so you can drop your game's shop layout inside.
- `"home"` (`MainMenuNavigationView.HomeTabId`) — default active tab (`_defaultTabId`).
- `"settings"` (`MainMenuNavigationView.SettingsTabId`) — `SettingsTabView`.

Keep these 3 default IDs if you use `MainMenuTab` enum helpers or `HomePopupCoordinator` (`_homeTabId = "home"`).

### Add a Custom Tab (e.g. `"events"`)

1. Duplicate a tab button under `BottomTabBar` (for example `EventsTab`) and replace its icon sprite.
2. Duplicate a panel under `TabViewport` (for example `EventsPanel`, keeping its sub-`Canvas` + `GraphicRaycaster`) and place your custom screen UI inside.
3. On `MainMenuNavigationView._tabs` in the Inspector, add a new `TabEntry`:
   - `Id`: `"events"` (matched case-insensitively; blank or duplicate IDs are automatically skipped and deactivated)
   - `Button`, `Root`, `IconRect`, `ActiveIndicator`, `PanelRoot`, `VisibleByDefault`

### Switch & Toggle Tabs at Runtime

```csharp
navView.TabIdChanged += tabId => Debug.Log($"Active tab: {tabId}");

navView.SelectTab("events");
navView.SetTabVisible(MainMenuNavigationView.ShopTabId, false);
```

- `SetTabVisible(tabId, false)` deactivates both the tab button and its `PanelRoot`, reflows slide offsets across visible panels, and falls back to `_defaultTabId` (or the first visible tab) if you hide the currently active tab.
- Subscribe to `TabIdChanged` to handle custom tab IDs (`TabChanged` only fires for the 3 built-in `MainMenuTab` values).

---

## How-To 2: Adding Arbitrarily Many Home Popup Buttons & Custom Popups

`HomeScreenView` hosts two bounded vertical `ScrollRect` rails (`LeftSideRail` and `RightSideRail`) anchored safely between `TopHudCanvas` and `PlayLevelButton`. Vertical scrolling is disabled until buttons overflow the rail height, then auto-enabled via `RefreshRailScrolling()`.

### Step 1: Add Side-Rail Buttons & Register Slots

1. Duplicate any button inside `HomePanel/LeftSideRail/Viewport/Content` or `HomePanel/RightSideRail/Viewport/Content` and swap its icon and label sprites. Add an optional badge child `RectTransform` for pulsing notifications.
2. In `HomeScreenView._popupButtons`, add a `HomePopupButtonSlot`:
   - `PopupId` (e.g., `HomePopupIds.StarterPack`, `HomePopupIds.NoAds`, or a custom ID like `"battle_pass"`)
   - `Button`
   - `BadgeRoot` (optional; toggles and pulses via `homeView.SetPopupBadgeVisible("battle_pass", true)`)
   - `VisibleByDefault` (toggle at runtime via `homeView.SetPopupButtonVisible("battle_pass", false)`)

Built-in ID constants in `HomePopupIds`: `"login_rewards"`, `"starter_pack"`, `"no_ads"`.

### Step 2: Implement `IHomePopup`

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.UILayout;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattlePassPopupView : MonoBehaviour, IHomePopup
{
    [SerializeField] private GameObject _popupRoot;
    [SerializeField] private Button _closeButton;

    private UniTaskCompletionSource _dismissTcs;

    public string PopupId => "battle_pass";
    public bool IsOpen { get; private set; }

    private void OnEnable() => _closeButton.onClick.AddListener(RequestClose);
    private void OnDisable() => _closeButton.onClick.RemoveListener(RequestClose);

    public async UniTask ShowAsync(CancellationToken ct)
    {
        IsOpen = true;
        _popupRoot.SetActive(true);
        _dismissTcs = new UniTaskCompletionSource();
        using (ct.Register(static s => ((UniTaskCompletionSource)s).TrySetCanceled(), _dismissTcs))
        {
            try { await _dismissTcs.Task; }
            catch (System.OperationCanceledException) { }
            finally { CloseImmediate(); }
        }
    }

    public void CloseImmediate()
    {
        if (!IsOpen) return;
        IsOpen = false;
        _dismissTcs?.TrySetCanceled();
        _dismissTcs = null;
        if (_popupRoot != null) _popupRoot.SetActive(false);
    }

    private void RequestClose() => _dismissTcs?.TrySetResult();
}
```

### Step 3: Register with `HomePopupCoordinator`

Either drag your popup `MonoBehaviour` into `HomePopupCoordinator._initialPopups` in the Inspector, or register and bind it in code during menu startup:

```csharp
popupCoordinator.Bind(homePopupQueue, androidBackHandler);
popupCoordinator.RegisterPopup(battlePassPopup);

if (loginPopup.HasClaimableReward)
{
    popupCoordinator.EnqueuePopup(HomePopupIds.LoginRewards);
}
popupCoordinator.EnqueuePopup("battle_pass");
popupCoordinator.ProcessQueueAsync(destroyCancellationToken).Forget();
```

`HomePopupCoordinator` automatically provides:

- **Single-modal lock & double-tap protection:** ignores overlapping clicks on `HomeScreenView.PopupButtonClicked` and blocks manual taps while `HomePopupQueue.IsProcessing` is active.
- **Priority queue integration:** `EnqueuePopup(id)` + `ProcessQueueAsync(ct)` drains popups in `PopupPriorityConfig` order.
- **Android Back handling:** pushes `CloseActiveImmediate` onto `AndroidBackHandler` while any popup is open (and suppresses `DailyWeeklyLoginPopupView`'s standalone back token so back never double-registers).
- **Tab-switch cleanup:** closes the active popup and cancels queue processing if the player leaves `_homeTabId` (`"home"`), and rejects popup opens while on other tabs.

---

## How-To 3: Wiring Gameplay Flow

Connect `LevelFlowController` (`PuzzleKit.Core`) to the views inside `GameplayHudLayout.prefab`:

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using PuzzleKit.UILayout;
using UnityEngine;

public sealed class GameplayUiPresenter : MonoBehaviour
{
    [SerializeField] private GameplayHudView _hud;
    [SerializeField] private LevelDifficultyIntroView _difficultyIntro;
    [SerializeField] private GameplayPausePopupView _pausePopup;
    [SerializeField] private WinPopupView _winPopup;
    [SerializeField] private LosePopupView _losePopup;
    [SerializeField] private CurrencyFlyAnimation _rewardFlyFx;

    private LevelFlowController _flow;
    private IEconomyService _economy;
    private IAdService _ads;
    private AdsManager _adsManager;
    private static readonly Cost ReviveCost = new Cost("coin", 100);
    private const long WinBaseCoins = 50;
    private const long WinAdCoins = 100;

    public void Bind(
        LevelFlowController flow,
        IInventoryService inventory,
        IEconomyService economy,
        IAdService ads,
        AdsManager adsManager,
        IAudioService audio,
        IHapticService haptics,
        AndroidBackHandler backHandler)
    {
        _flow = flow;
        _economy = economy;
        _ads = ads;
        _adsManager = adsManager;

        _hud.BindBoosters(inventory);
        _pausePopup.Bind(audio, haptics, backHandler);

        _hud.PauseClicked += HandlePauseClicked;
        _hud.BoosterUseRequested += HandleBoosterUseRequested;
        _pausePopup.Resumed += HandlePauseResumed;
        _pausePopup.RestartRequested += HandleRestartRequested;

        _winPopup.BaseRewardClaimed += HandleBaseRewardClaimed;
        _winPopup.AdRewardRequested += HandleAdRewardRequested;
        _winPopup.NextLevelClicked += HandleNextLevelClicked;

        _losePopup.PaidReviveRequested += HandlePaidReviveRequested;
        _losePopup.AdReviveRequested += HandleAdReviveRequested;
        _losePopup.ReviveDeclined += HandleReviveDeclined;
        _losePopup.RetryClicked += HandleRetryClicked;

        _flow.ReviveOffered += HandleReviveOffered;
        _flow.LevelFinished += HandleLevelFinished;
    }

    private void OnDestroy()
    {
        _hud.PauseClicked -= HandlePauseClicked;
        _hud.BoosterUseRequested -= HandleBoosterUseRequested;
        _pausePopup.Resumed -= HandlePauseResumed;
        _pausePopup.RestartRequested -= HandleRestartRequested;

        _winPopup.BaseRewardClaimed -= HandleBaseRewardClaimed;
        _winPopup.AdRewardRequested -= HandleAdRewardRequested;
        _winPopup.NextLevelClicked -= HandleNextLevelClicked;

        _losePopup.PaidReviveRequested -= HandlePaidReviveRequested;
        _losePopup.AdReviveRequested -= HandleAdReviveRequested;
        _losePopup.ReviveDeclined -= HandleReviveDeclined;
        _losePopup.RetryClicked -= HandleRetryClicked;

        if (_flow != null)
        {
            _flow.ReviveOffered -= HandleReviveOffered;
            _flow.LevelFinished -= HandleLevelFinished;
        }

        _hud.UnbindBoosters();
        _pausePopup.Unbind();
    }

    public async UniTask StartCurrentLevelWithIntroAsync(CancellationToken ct)
    {
        _winPopup.Hide();
        _losePopup.Hide();
        await _flow.StartCurrentLevelAsync(ct);
        if (_flow.CurrentDescriptor == null) return;

        _hud.SetLevel(_flow.CurrentLevelIndex + 1);
        LevelDifficultyTier tier = LevelDifficultyIntroView.ResolveTier(_flow.CurrentDescriptor.difficulty);
        await _difficultyIntro.PlayIntroAsync(tier, ct);
    }

    private void HandlePauseClicked()
    {
        _flow.Pause();
        _pausePopup.Show();
    }

    private void HandleBoosterUseRequested(string boosterId) =>
        _flow.TryUseBoosterAsync(boosterId, destroyCancellationToken).Forget();

    private void HandlePauseResumed() => _flow.Resume();

    private void HandleRestartRequested() =>
        _flow.RestartAsync(destroyCancellationToken).Forget();

    private void HandleBaseRewardClaimed() => ClaimWinCoins(WinBaseCoins);

    private void HandleAdRewardRequested() =>
        HandleAdWinRewardAsync(destroyCancellationToken).Forget();

    private void HandleNextLevelClicked() =>
        StartCurrentLevelWithIntroAsync(destroyCancellationToken).Forget();

    private void HandlePaidReviveRequested() =>
        HandlePaidReviveAsync(destroyCancellationToken).Forget();

    private void HandleAdReviveRequested() =>
        HandleAdReviveAsync(destroyCancellationToken).Forget();

    private void HandleReviveDeclined() =>
        _flow.DeclineReviveAsync(destroyCancellationToken).Forget();

    private void HandleRetryClicked()
    {
        _losePopup.Hide();
        _flow.RestartAsync(destroyCancellationToken).Forget();
    }

    private void HandleReviveOffered(LevelDescriptor descriptor, LevelOutcome outcome)
    {
        _losePopup.ShowReviveOffer(ReviveCost.amount, _economy.CanAfford(ReviveCost), _ads.IsRewardedReady("revive"));
    }

    private async UniTaskVoid HandlePaidReviveAsync(CancellationToken ct)
    {
        if (!_economy.TrySpend(ReviveCost, "revive"))
        {
            _losePopup.PlayPaidErrorFeedback();
            return;
        }

        _losePopup.Hide();
        await _flow.AcceptReviveAsync("coins", ct);
    }

    private async UniTaskVoid HandleAdReviveAsync(CancellationToken ct)
    {
        _losePopup.SetReviveInteractionEnabled(false);
        AdResult result = await _adsManager.ShowRewardedAsync("revive", _flow.CurrentLevelIndex, ct);
        if (result != AdResult.Completed)
        {
            _losePopup.SetReviveOptionsState(_economy.CanAfford(ReviveCost), _ads.IsRewardedReady("revive"));
            _losePopup.SetReviveInteractionEnabled(true);
            return;
        }

        _losePopup.Hide();
        await _flow.AcceptReviveAsync("rewarded_ad", ct);
    }

    private void HandleLevelFinished(LevelDescriptor descriptor, LevelOutcome outcome)
    {
        if (outcome.IsWin)
        {
            _winPopup.Show(WinBaseCoins, WinAdCoins, _ads.IsRewardedReady("win_bonus"));
            return;
        }

        _losePopup.ShowFinalLose();
    }

    private async UniTaskVoid HandleAdWinRewardAsync(CancellationToken ct)
    {
        _winPopup.SetRewardInteractionEnabled(false);
        AdResult result = await _adsManager.ShowRewardedAsync("win_bonus", _flow.CurrentLevelIndex, ct);
        if (result != AdResult.Completed)
        {
            _winPopup.SetAdRewardAvailable(_ads.IsRewardedReady("win_bonus"));
            _winPopup.SetRewardInteractionEnabled(true);
            return;
        }

        ClaimWinCoins(WinAdCoins);
    }

    private void ClaimWinCoins(long amount)
    {
        _winPopup.SetRewardInteractionEnabled(false);
        _economy.Grant("coin", amount, "level_win");
        _rewardFlyFx.PlayFromTransform(_winPopup.VfxAnchor);
        _winPopup.RevealNavigation();
    }
}
```

- Show the moves counter only for move-limited games with `_hud.SetMovesVisible(true)` and `_hud.SetMoves(movesLeft)`.
- Always call `AdsManager.ShowRewardedAsync(...)` rather than `IAdService.ShowRewardedAsync(...)` directly so Core policy checks, audio suspension, and analytics run.

---

[Wiki Home](Home.md) · [Core (`com.duktofn.puzzlekit-core`)](com.duktofn.puzzlekit-core.md) · [Game Feel (`com.duktofn.puzzlekit-game-feel`)](com.duktofn.puzzlekit-game-feel.md) · [Game Editor (`com.duktofn.puzzlekit-game-editor`)](com.duktofn.puzzlekit-game-editor.md)
