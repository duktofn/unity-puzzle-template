# PuzzleKit UI Layout (`com.duktofn.puzzlekit-ui-layout`)

[Read the English version](../com.duktofn.puzzlekit-ui-layout.md)

**Phiên bản:** `0.2.0` · **Tag:** `com.duktofn.puzzlekit-ui-layout@0.2.0` · **Namespace:** `PuzzleKit.UILayout` · **Unity:** `6000.7` (6.7 LTS)

Bộ layout UI game puzzle màn hình dọc (`1080x2340`), thanh điều hướng tab dưới mở rộng động, bộ điều phối popup màn hình Home, các view HUD/kết màn gameplay và công cụ 1 chạm để tạo prefab mẫu kèm scene preview.

---

## Cài đặt

Thêm scoped registry của PrimeTween và các gói phụ thuộc bắt buộc vào `Packages/manifest.json`:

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

## Bắt đầu nhanh: Tạo Prefab mẫu & Scene Preview

Chạy lệnh menu sau trong Unity:

**Tools > PuzzleKit > UI Layout > Build UI Layout Prefabs & Preview Scene** (`UILayoutBuilder.BuildDefaultAssets`)

Lệnh này sinh toàn bộ file vào `Assets/Starter/UILayout/` (`UILayoutBuilder.DefaultOutputFolder`):

- `Sprites/RoundedRect.png`, `Sprites/RoundedPill.png`, `Sprites/Circle.png` — sprite UI placeholder tạo tự động.
- `Prefabs/LoadingScreen.prefab` — `LoadingScreenView`.
- `Prefabs/MainMenuLayout.prefab` — `TopHudBarView`, `MainMenuNavigationView`, `HomeScreenView`, `SettingsTabView`, `DailyWeeklyLoginPopupView`, `HomePopupCoordinator`, cùng `CoinFlyFx` / `GemFlyFx` (`CurrencyFlyAnimation` đặt dưới `ContentRoot`, bên ngoài root popup).
- `Prefabs/GameplayHudLayout.prefab` — `GameplayHudView`, 3× `BoosterOptionSlotView`, `LevelDifficultyIntroView`, `GameplayPausePopupView`, `WinPopupView`, `LosePopupView`.
- `UILayoutPreview.unity` — scene preview màn hình dọc sẵn dùng (`MainMenuLayout` đang bật; `LoadingScreen` và `GameplayHudLayout` tắt sẵn để bật/tắt kiểm tra nhanh).

Mỗi prefab đều dùng `ScreenSpaceOverlay`, `CanvasScaler` (`ScaleWithScreenSize`, `1080x2340`, `Expand`), `SafeAreaFitter` và `ResponsiveWidthFitter` (`MaxWidth = 1120`), đồng thời tự gắn `Assets/Starter/Configs/UIGameFeelPreset.asset` nếu có. Muốn xuất ra thư mục tùy chọn dưới `Assets/`, gọi `UILayoutBuilder.BuildIntoFolder(string outputAssetFolder, bool createPreviewScene = true)`.

---

## Quy tắc Art & Text

> [!IMPORTANT]
> **Mọi nhãn UI tĩnh đều là sprite `UnityEngine.UI.Image` — tuyệt đối không dùng `TMP_Text`.**
>
> `TMP_Text` chỉ dành riêng cho **con số động theo thời gian thực / chuỗi level** và **`TMP_Dropdown` chọn ngôn ngữ ở Settings (`captionText`, `itemText`)**. Hãy thay các sprite placeholder `*LabelImage` / `*TitleImage` bằng asset đồ họa hoặc bản dịch hình ảnh của game bạn.

Danh sách `TMP_Text` hợp lệ đã được kiểm tra (ràng buộc bởi `UILayoutBuilderEditModeTests.AllPrefabs_ContainZeroStaticTmpTexts`):

- `LoadingScreen.prefab`: `LoadingScreenView._percentText`
- `MainMenuLayout.prefab`: `TopHudBarView._coinText`, `_secondaryText`, `HomeScreenView._playLevelText`, `SettingsTabView._languageDropdown` (`captionText`, `itemText`), `DailyWeeklyLoginPopupView._dailyAmountText`, `WeeklyDaySlotView[0..6].AmountText`
- `GameplayHudLayout.prefab`: `GameplayHudView._levelText`, `_movesText`, `BoosterOptionSlotView[0..2]._countText`, `WinPopupView._adRewardAmountText`, `_baseRewardAmountText`, `LosePopupView._payCostText`

Mọi lần cập nhật số đều dùng `TMP_Text.SetText(...)` / `stackalloc char[24]` để tránh cấp phát rác (zero-alloc).

---

## Tra cứu từng màn hình

| Màn hình / Component | Prefab | Phương thức & Property chính | Sự kiện |
|---|---|---|---|
| `LoadingScreenView` | `LoadingScreen` | `SetProgress(float normalizedProgress, bool animate = true)`, `SetProgressImmediate(float)`, `Show()`, `Hide()` | — |
| `TopHudBarView` | `MainMenuLayout` | `Bind(IEconomyService, string primaryCurrencyId = "coin", string secondaryCurrencyId = "gem")`, `Unbind()`, `SetBalances(long, long, bool animate = false)`, `CoinPillRect`, `SecondaryPillRect` | `ProfileClicked`, `AddCoinClicked`, `AddSecondaryClicked` |
| `MainMenuNavigationView` (`TabEntry`, `MainMenuTab`) | `MainMenuLayout` | `SelectTab(string tabId, bool animate = true)`, `SelectTab(MainMenuTab, bool animate = true)`, `SetTabVisible(string tabId, bool visible, bool animate = false)`, `IsTabVisible(string)`, `ActiveTabId`, `ActiveTab`, `TabCount`, `Tabs`, `ToTabId(MainMenuTab)`, `TryToDefaultTab(string, out MainMenuTab)` | `TabIdChanged` (`Action<string>`), `TabChanged` (`Action<MainMenuTab>`) |
| `HomeScreenView` (`HomePopupButtonSlot`, `HomePopupIds`) | `MainMenuLayout` | `SetLevel(int)`, `SetPopupButtonVisible(string, bool)`, `SetPopupBadgeVisible(string, bool)`, `IsPopupButtonVisible(string)`, `IsPopupBadgeVisible(string)`, `RefreshRailScrolling()`, `PlayButtonRect`, `PopupButtons` | `PlayClicked`, `PopupButtonClicked` (`Action<string>`) |
| `SettingsTabView` | `MainMenuLayout` | `Bind(IAudioService, IHapticService, ILocalizationService, IConsentService = null)`, `Unbind()`, `Refresh()` — nối toggle & slider SFX/Music, toggle rung, `TMP_Dropdown` chọn ngôn ngữ và nút Privacy hiện có điều kiện (`RequiresPrivacyOptions`) | — |
| `DailyWeeklyLoginPopupView` (`WeeklyDaySlotView`, `IHomePopup`) | `MainMenuLayout` | `Bind(IRewardService, RewardConfig, AndroidBackHandler = null)`, `Unbind()`, `Refresh()`, `Show()`, `ShowAsync(CancellationToken)`, `Hide()`, `CloseImmediate()`, `PopupId`, `IsOpen`, `HasClaimableReward` — thẻ Daily + lưới Weekly 3×2 (D1–D6) + thẻ D7 cao + cứu Streak + hiệu ứng xu bay | `DailyClaimed`, `WeeklyClaimed`, `StreakRecovered`, `ClaimableStateChanged`, `Closed` |
| `HomePopupCoordinator` | `MainMenuLayout` | `Bind(HomePopupQueue = null, AndroidBackHandler = null)`, `Unbind()`, `RegisterPopup(IHomePopup)`, `UnregisterPopup(string)`, `TryGetPopup(string, out IHomePopup)`, `TryOpen(string)`, `TryOpenAsync(string, CancellationToken = default)`, `EnqueuePopup(string)`, `ProcessQueueAsync(CancellationToken = default)`, `CloseActiveImmediate()`, `ActivePopupId`, `IsPopupOpen` | `PopupOpened`, `PopupClosed` |
| `GameplayHudView` + `BoosterOptionSlotView` | `GameplayHudLayout` | HUD: `SetLevel(int)`, `SetMovesVisible(bool)`, `SetMoves(int)`, `SetFastSpeed(bool, bool notify = false)`, `BindBoosters(IInventoryService)`, `UnbindBoosters()`, `SetBoostersVisible(bool)`, `IsFastSpeed`, `BoosterSlots`. Slot: `Configure(string)`, `Bind(IInventoryService)`, `Unbind()`, `SetCount(int)`, `SetLocked(bool)`, `BoosterId`, `Count`, `IsLocked`. Vùng bàn chơi ở giữa không có raycast target chặn chạm. | HUD: `PauseClicked`, `SpeedToggled`, `BoosterUseRequested`, `BoosterBuyRequested`. Slot: `UseRequested`, `BuyRequested` |
| `LevelDifficultyIntroView` (`LevelDifficultyTier`) | `GameplayHudLayout` | `static ResolveTier(int difficulty)` (`<=0` `Normal`, `1` `Easy`, `2` `Hard`, `>=3` `SuperHard`), `PlayIntroAsync(LevelDifficultyTier, CancellationToken)`, `IsShowing`. `Normal` trả về ngay; chạm vào nền để bỏ qua phần chờ. | — |
| `GameplayPausePopupView` | `GameplayHudLayout` | `Bind(IAudioService, IHapticService, AndroidBackHandler = null)`, `Unbind()`, `Refresh()`, `Show()`, `Hide()`, `IsOpen` — SFX/Music/Haptics + Restart/Home/Close | `Resumed`, `RestartRequested`, `HomeRequested` |
| `WinPopupView` | `GameplayHudLayout` | 2 pha Thưởng → Điều hướng: `Show(long baseReward, long adReward, bool isAdAvailable = true)`, `SetAdRewardAvailable(bool)`, `SetRewardInteractionEnabled(bool)`, `RevealNavigation()`, `Hide()`, `IsOpen`, `IsNavigationPhase`, `VfxAnchor` | `AdRewardRequested`, `BaseRewardClaimed`, `NextLevelClicked`, `HomeClicked` |
| `LosePopupView` | `GameplayHudLayout` | 2 pha Hồi sinh → Điều hướng: `ShowReviveOffer(long paidCost, bool canAffordPaid, bool isAdAvailable)`, `ShowFinalLose()`, `SetReviveOptionsState(bool, bool)`, `SetReviveInteractionEnabled(bool)`, `PlayPaidErrorFeedback()`, `Hide()`, `IsOpen`, `IsRevivePhase` | `PaidReviveRequested`, `AdReviveRequested`, `ReviveDeclined`, `RetryClicked`, `HomeClicked` |

---

## Hướng dẫn 1: Thêm & ẩn/hiện tab điều hướng dưới

`MainMenuLayout.prefab` có sẵn 3 `TabEntry` mặc định gắn trên `TabViewport` (`MainMenuNavigationView`):

- `"shop"` (`MainMenuNavigationView.ShopTabId`) — `ShopPanel` được để trống để bạn tự đặt layout cửa hàng của game.
- `"home"` (`MainMenuNavigationView.HomeTabId`) — tab active mặc định (`_defaultTabId`).
- `"settings"` (`MainMenuNavigationView.SettingsTabId`) — `SettingsTabView`.

Giữ nguyên 3 ID mặc định này nếu bạn dùng helper enum `MainMenuTab` hoặc `HomePopupCoordinator` (`_homeTabId = "home"`).

### Thêm tab tùy chỉnh (ví dụ `"events"`)

1. Nhân bản một nút tab dưới `BottomTabBar` (ví dụ `EventsTab`) rồi thay sprite icon.
2. Nhân bản một panel dưới `TabViewport` (ví dụ `EventsPanel`, giữ lại sub-`Canvas` + `GraphicRaycaster`) và đặt UI màn hình của bạn vào trong.
3. Trong Inspector của `MainMenuNavigationView._tabs`, thêm một `TabEntry` mới:
   - `Id`: `"events"` (không phân biệt hoa/thường; ID rỗng hoặc trùng sẽ tự động bị bỏ qua và tắt)
   - `Button`, `Root`, `IconRect`, `ActiveIndicator`, `PanelRoot`, `VisibleByDefault`

### Chuyển & ẩn/hiện tab ở runtime

```csharp
navView.TabIdChanged += tabId => Debug.Log($"Active tab: {tabId}");

navView.SelectTab("events");
navView.SetTabVisible(MainMenuNavigationView.ShopTabId, false);
```

- `SetTabVisible(tabId, false)` sẽ tắt cả nút tab lẫn `PanelRoot`, tính lại vị trí trượt cho các panel đang hiện và tự chuyển về `_defaultTabId` (hoặc tab hiển thị đầu tiên) nếu bạn ẩn đúng tab đang mở.
- Hãy đăng ký `TabIdChanged` để nhận các ID tab tùy chỉnh (`TabChanged` chỉ phát cho 3 giá trị `MainMenuTab` có sẵn).

---

## Hướng dẫn 2: Thêm không giới hạn nút popup ở Home & popup tùy chỉnh

`HomeScreenView` có hai thanh `ScrollRect` dọc có giới hạn (`LeftSideRail` và `RightSideRail`), được neo an toàn giữa `TopHudCanvas` và `PlayLevelButton`. Cuộn dọc mặc định tắt cho tới khi số nút vượt quá chiều cao thanh, sau đó tự bật khi gọi `RefreshRailScrolling()`.

### Bước 1: Thêm nút bên cạnh & đăng ký slot

1. Nhân bản một nút bất kỳ bên trong `HomePanel/LeftSideRail/Viewport/Content` hoặc `HomePanel/RightSideRail/Viewport/Content` rồi thay sprite icon và nhãn. Có thể thêm `RectTransform` con làm badge để nhấp nháy thông báo.
2. Trong `HomeScreenView._popupButtons`, thêm một `HomePopupButtonSlot`:
   - `PopupId` (ví dụ `HomePopupIds.StarterPack`, `HomePopupIds.NoAds`, hoặc ID tùy chỉnh như `"battle_pass"`)
   - `Button`
   - `BadgeRoot` (tùy chọn; bật/tắt và nhấp nháy qua `homeView.SetPopupBadgeVisible("battle_pass", true)`)
   - `VisibleByDefault` (bật/tắt ở runtime qua `homeView.SetPopupButtonVisible("battle_pass", false)`)

Các hằng ID tích hợp sẵn trong `HomePopupIds`: `"login_rewards"`, `"starter_pack"`, `"no_ads"`.

### Bước 2: Cài đặt `IHomePopup`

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

### Bước 3: Đăng ký với `HomePopupCoordinator`

Kéo `MonoBehaviour` popup của bạn vào `HomePopupCoordinator._initialPopups` trong Inspector, hoặc bind và đăng ký bằng code khi khởi tạo menu:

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

`HomePopupCoordinator` tự động lo các việc sau:

- **Khóa đơn modal & chống bấm đúp:** bỏ qua click chồng chéo trên `HomeScreenView.PopupButtonClicked` và chặn bấm tay khi `HomePopupQueue.IsProcessing` đang chạy.
- **Tích hợp hàng đợi ưu tiên:** `EnqueuePopup(id)` + `ProcessQueueAsync(ct)` mở lần lượt các popup theo thứ tự trong `PopupPriorityConfig`.
- **Xử lý nút Back Android:** đẩy `CloseActiveImmediate` vào `AndroidBackHandler` khi có popup đang mở (đồng thời tắt token Back độc lập của `DailyWeeklyLoginPopupView` để không đăng ký trùng).
- **Dọn dẹp khi chuyển tab:** tự đóng popup đang mở và hủy hàng đợi nếu người chơi rời khỏi `_homeTabId` (`"home"`), đồng thời từ chối mở popup khi đang ở tab khác.

---

## Hướng dẫn 3: Nối luồng gameplay

Kết nối `LevelFlowController` (`PuzzleKit.Core`) với các view trong `GameplayHudLayout.prefab`:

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

- Chỉ bật bộ đếm lượt cho game giới hạn nước đi bằng `_hud.SetMovesVisible(true)` và `_hud.SetMoves(movesLeft)`.
- Luôn gọi `AdsManager.ShowRewardedAsync(...)` thay vì gọi thẳng `IAdService.ShowRewardedAsync(...)` để các kiểm tra chính sách, tạm dừng âm thanh và analytics trong Core vẫn chạy đầy đủ.

---

[Trang chủ Wiki](Home.md) · [Core (`com.duktofn.puzzlekit-core`)](com.duktofn.puzzlekit-core.md) · [Game Feel (`com.duktofn.puzzlekit-game-feel`)](com.duktofn.puzzlekit-game-feel.md) · [Game Editor (`com.duktofn.puzzlekit-game-editor`)](com.duktofn.puzzlekit-game-editor.md)
