# PuzzleKit Core (`com.duktofn.puzzlekit-core`)

[Read the English version](../com.duktofn.puzzlekit-core.md)

Nền tảng tái sử dụng cho game puzzle mobile, cung cấp DI scope bằng VContainer, khởi động theo giai đoạn (staged boot), lưu JSON an toàn khi crash, luồng level/đồng bộ CDN, kinh tế/phần thưởng/ưu đãi, điều phối monetization, âm thanh/rung/đa ngôn ngữ, các bộ fitter theo viewport và guard cho bản build Release.

## Thông tin gói & Cài đặt

| Trường | Giá trị |
|---|---|
| **Package ID** | `com.duktofn.puzzlekit-core` |
| **Version** | `0.3.0` |
| **Unity** | `6000.7` (`6000.7.0f1` LTS, IL2CPP) |
| **Assemblies** | `PuzzleKit.Core.Runtime` (`PuzzleKit.Core`), `PuzzleKit.Core.Editor` (`PuzzleKit.Core.Editor`) |
| **Declared Dependencies** | `com.unity.inputsystem` (`6.7.0`), `com.unity.nuget.newtonsoft-json` (`3.2.2`), `com.unity.ugui` (`2.7.0`) |
| **Required Peer Packages** | `com.cysharp.unitask` (`2.5.12`), `jp.hadashikick.vcontainer` (`1.20.0`) |

Thêm vào `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0"
  }
}
```

---

## Bắt đầu nhanh

### 1. Kế thừa `RootLifetimeScope` trong scene Boot

Gắn subclass của bạn vào một GameObject gốc trong scene Boot (`DontDestroyOnLoad` được xử lý tự động) và gán các ScriptableObject config cần thiết (`BootConfig`, `SaveConfig`, `LevelConfig`, `CurrencyConfig`, `InventoryConfig`, `TimeConfig`, `AdsConfig`, `IapConfig`, ...) trong Inspector.

```csharp
using PuzzleKit.Core;
using VContainer;

namespace MyGame
{
    public sealed class GameRootLifetimeScope : RootLifetimeScope
    {
        protected override void ConfigureMonetizationServices(IContainerBuilder builder)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || PUZZLEKIT_DEBUG
            base.ConfigureMonetizationServices(builder);
#else
            builder.Register<MyAdService>(Lifetime.Singleton).As<IAdService>();
            builder.Register<MyConsentService>(Lifetime.Singleton).As<IConsentService>();
            builder.Register<MyIapService>(Lifetime.Singleton).As<IIapService>();
            builder.Register<MyReceiptValidator>(Lifetime.Singleton).As<IReceiptValidator>();
            builder.Register<MyAnalyticsCollector>(Lifetime.Singleton).As<IAnalyticsCollector>();
#endif
        }

        protected override void ConfigureGameServices(IContainerBuilder builder)
        {
            builder.Register<MyGameplayFactory>(Lifetime.Singleton).As<IGameplayFactory>();
            builder.Register<MyCustomSaveSection>(Lifetime.Singleton);
            builder.RegisterBuildCallback(resolver =>
                resolver.Resolve<ISaveService>().RegisterSection(resolver.Resolve<MyCustomSaveSection>()));
        }
    }
}
```

Gọi `BootRunner.RunAsync(ct)` từ điểm vào của scene Boot để chạy tuần tự Stage 1 (`BootStage.LocalCritical`), chạy song song Stage 2 (`BootStage.NetworkAndSdk`) trong giới hạn `BootConfig.NetworkStageTimeoutSeconds`, kích hoạt `BackgroundRetryRunner` cho các tác vụ Stage 2 bị timeout/lỗi, rồi chuyển tới `BootConfig.HomeSceneName` (hoặc `GameplaySceneName` ở lần mở đầu tiên khi bật `FirstTimeDirectToLevel1`).

### 2. Triển khai ranh giới gameplay (`ILevelSession` & `IGameplayFactory`)

Triển khai `ILevelSession` (cùng các interface tùy chọn `IRevivable` và `IBoosterHandler`) trong assembly game có tham chiếu tới `PuzzleKit.Core.Runtime`:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;

namespace MyGame
{
    public sealed class MyLevelSession : ILevelSession, IRevivable, IBoosterHandler
    {
        private bool _revivedOnce;

        public event Action<LevelOutcome> Completed;
        public bool CanRevive => !_revivedOnce;

        public UniTask LoadAsync(LevelContext context, CancellationToken ct) => UniTask.CompletedTask;
        public void StartLevel() { }
        public void Pause() { }
        public void Resume() { }
        public UniTask RestartAsync(CancellationToken ct) => UniTask.CompletedTask;

        public UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct)
        {
            _revivedOnce = true;
            return UniTask.FromResult(true);
        }

        public bool CanUseBooster(string boosterId) => true;
        public UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct) => UniTask.FromResult(true);
        public ValueTask DisposeAsync() => default;
    }

    public sealed class MyGameplayFactory : IGameplayFactory
    {
        public UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor descriptor, CancellationToken ct)
        {
            return UniTask.FromResult<ILevelSession>(new MyLevelSession());
        }
    }
}
```

### 3. Đăng ký `LevelFlowController` trong subclass của `GameplayScope`

```csharp
using PuzzleKit.Core;
using VContainer;

namespace MyGame
{
    public sealed class MyGameplayScope : GameplayScope
    {
        protected override void ConfigureGameplayServices(IContainerBuilder builder)
        {
            builder.Register<LevelFlowController>(Lifetime.Scoped);
        }
    }
}
```

Gọi `LevelFlowController.StartCurrentLevelAsync(ct)` hoặc `StartLevelByIndexAsync(index, ct)`. Đăng ký lắng nghe `StateChanged`, `ReviveOffered`, `LevelFinished`, và `ComingSoonReached`. Khi `ReviveOffered` phát ra (`LevelFlowState.AwaitingRevive`), xử lý qua `AcceptReviveAsync(source, ct)` hoặc `DeclineReviveAsync(ct)`.

### 4. Lưu dữ liệu riêng của game bằng `ISaveSection`

```csharp
using PuzzleKit.Core;
using UnityEngine;

namespace MyGame
{
    public sealed class MyCustomSaveSection : ISaveSection
    {
        public string SectionKey => "my_game_meta";
        public int TutorialStep { get; set; }

        public string SerializeJson() => JsonUtility.ToJson(new Dto { tutorialStep = TutorialStep });

        public void DeserializeJson(string json)
        {
            Dto dto = JsonUtility.FromJson<Dto>(json);
            TutorialStep = dto != null ? dto.tutorialStep : 0;
        }

        public void ResetToDefault() => TutorialStep = 0;

        [System.Serializable]
        private sealed class Dto { public int tutorialStep; }
    }
}
```

Đăng ký section bằng `ISaveService.RegisterSection(section)` (hủy đăng ký khi giải phóng scope qua `UnregisterSection(sectionKey)`). Nếu `ISaveService.IsLoaded` đã là `true` tại thời điểm đăng ký, `JsonSaveService` sẽ nạp ngay dữ liệu cho section từ `State.customSections`.

---

## Tham chiếu hệ thống Core & Điểm mở rộng

### DI, Boot & Messaging

| Kiểu | Thành phần chính | Ghi chú |
|---|---|---|
| `RootLifetimeScope` | `ConfigureCoreServices`, `ConfigureMonetizationServices`, `ConfigureGameServices` | Root scope `DontDestroyOnLoad`; chỉ đăng ký service khi ScriptableObject config tương ứng đã được gán. |
| `HomeScope` | `ConfigureHomeServices` | Đăng ký `HomePopupQueue` theo scope với `PopupPriorityConfig` tùy chọn. |
| `GameplayScope` | `ConfigureGameplayServices` | Child scope có thể hủy cho các service gameplay gắn với scene. |
| `BootRunner` | `Progress`, `IsCompleted`, `ResolvedNextScene`, `RunAsync(ct)`, `ResolveNextScene()` | Chạy tuần tự `BootStage.LocalCritical`, sau đó chạy song song `BootStage.NetworkAndSdk` có timeout. |
| `IBootTask` | `Stage`, `Order`, `ExecuteAsync(ct)` | Có sẵn: `SaveLoadBootTask`, `SessionStartBootTask`, `TimeSyncBootTask`, `RemoteConfigBootTask`, `RemoteLevelSyncBootTask`, `ConsentAndIapBootTask`. |
| `BackgroundRetryRunner` | `RegisterFailed`, `RunPendingAsync`, `IsPending`, `OperationSucceeded` | Thử lại các tác vụ Stage 2 bị lỗi ở nền mà không chặn boot. |
| `IMessageBus` / `MessageBus` | `Publish<T>(in T)`, `Subscribe<T>(Action<T>)` | Message dạng struct: `LevelCompletedMessage`, `CurrencyChangedMessage`, `EntitlementChangedMessage`, `AdVisibilityChangedMessage`, `SaveCompletedMessage`. |
| `IReadOnlyObservableProperty<T>` / `ObservableProperty<T>` | `Value`, `Subscribe(listener, notifyImmediately = true)` | Thông báo snapshot dạng copy-on-write, hỗ trợ phát lại giá trị hiện tại khi đăng ký muộn. |

### Lưu trữ (`ISaveService` & `JsonSaveService`)

| Kiểu | Thành phần chính | Ghi chú |
|---|---|---|
| `ISaveService` | `IsLoaded`, `State`, `StateReloaded`, `LoadAsync`, `SaveAsync` (`UniTask<bool>`), `SaveImmediate`, `BeginSaveBatch`, `RegisterSection`, `UnregisterSection`, `RequestDebouncedSave`, `WipeAll` | An toàn khi crash với `.tmp` + `Flush(true)` + khôi phục `File.Replace`/`.bak`; hỗ trợ HMAC-SHA256 và XOR obfuscation tùy chọn qua `SaveConfig`. |
| `ISaveSection` | `SectionKey`, `SerializeJson`, `DeserializeJson`, `ResetToDefault` | Dữ liệu tách biệt của từng game, lưu trong `PlayerSaveState.customSections`. |
| `ISaveMigration` | `FromVersion`, `ToVersion`, `Migrate(JObject root)` | Đăng ký dưới dạng `ISaveMigration` trong DI; `SaveMigrationPipeline` chạy tuyến tính `k -> k+1`. |
| `SaveLifecycleHook` | Tự động gắn bởi `RootLifetimeScope` | Kích hoạt `SaveImmediate(SaveReason.AppPause/AppQuit)`, tách phiên cho `SessionTracker`, và gọi `ITimeService.SyncAsync` khi resume. |

### Level & Luồng gameplay

| Kiểu | Thành phần chính | Ghi chú |
|---|---|---|
| `ILevelSession` | `Completed`, `LoadAsync`, `StartLevel`, `Pause`, `Resume`, `RestartAsync`, `DisposeAsync` | Ranh giới gameplay cốt lõi; phát ra `LevelOutcome(isWin, moves, durationSeconds, boostersUsed)`. |
| `IRevivable` | `CanRevive`, `TryReviveAsync(ReviveContext, ct)` | Tùy chọn trên session; trì hoãn ghi nhận thua cho đến khi người chơi đồng ý, từ chối hoặc hồi sinh thất bại. |
| `IBoosterHandler` | `CanUseBooster(boosterId)`, `TryUseBoosterAsync(boosterId, ct)` | Tùy chọn trên session; phối hợp với `IInventoryService` và ghi nhận `booster_used`. |
| `IGameplayFactory` | `CreateSessionAsync(LevelDescriptor, ct)` | Factory do game triển khai để tạo session cho từng level. |
| `LevelFlowController` | `State`, `CurrentDescriptor`, `CurrentLevelIndex`, `CurrentSession`, `StartCurrentLevelAsync`, `StartLevelByIndexAsync`, `Pause`, `Resume`, `RestartAsync`, `TryUseBoosterAsync`, `AcceptReviveAsync`, `DeclineReviveAsync` | Các trạng thái: `Idle`, `Loading`, `Playing`, `Paused`, `AwaitingRevive`, `Completed`, `ComingSoon`. |
| `ILevelDataProvider` | `GetManifestAsync`, `LoadLevelJsonAsync` | Sử dụng `CompositeLevelDataProvider` (cache CDN của `RemoteLevelSyncService` với fallback im lặng về `BuiltInLevelDataProvider` trong `StreamingAssets/<builtInLevelsSubfolder>/`). |

### Kinh tế, Thời gian, Monetization, Telemetry & Nền tảng

| Kiểu | Thành phần chính | Ghi chú |
|---|---|---|
| `ITimeService` | `IsTimeVerified`, `UtcNow`, `DebugOffset`, `SyncAsync` | `AuthoritativeTimeService` neo header HTTPS `Date`+`Age` vào `IMonotonicClock`. |
| `IEconomyService` | `GetBalance`, `CanAfford`, `TrySpend`, `Grant`, `SetBalance`, `ObserveBalance` | Ví tiền tệ kép (`CurrencyConfig`, `ShopConfig`), hỗ trợ ghi đè giá từ xa. |
| `IInventoryService` | `GetCount`, `Add`, `TryConsume`, `SetCount`, `ObserveCount` | Đếm vật phẩm theo ID chuỗi (`InventoryConfig`). |
| `IRewardService` | `IsDailyEnabled`, `IsWeeklyEnabled`, `CanClaimDaily`, `CanClaimWeekly`, `CanRecoverWeeklyStreak`, `WeeklyStreakDay`, `ClaimDaily`, `ClaimWeekly`, `TryRecoverWeeklyStreak` | Điểm danh Daily & Weekly chống chỉnh đồng hồ (`RewardConfig`). |
| `IEventDealService` | `GetActiveDeals`, `TryUnlockPersonalDeal`, `MarkDealClaimed` | Khung giờ UTC cố định và đếm ngược mở khóa cá nhân (`EventDealConfig`). |
| `IAdService` / `AdsManager` | `AdsManager`: `HasRemoveAds`, `RefreshBanner`, `ShowInterstitialAsync`, `ShowRewardedAsync`, `SessionInterstitialCount`, `SessionRewardedCount` | Thực thi level tối thiểu, trễ quảng cáo đầu tiên, cooldown, giới hạn theo ngày trong `AdsConfig`, và `RemoveAdsMode`. |
| `IConsentService` | `RequiresPrivacyOptions`, `Status`, `RequestConsentAsync`, `ShowPrivacyOptionsAsync` | Chạy trước khi khởi tạo quảng cáo thông qua `ConsentAndIapBootTask`. |
| `IIapService` / `PurchaseProcessor` | `IIapService`: `IsInitialized`, `InitializeAsync`, `GetProduct`, `PurchaseAsync`, `RestorePurchasesAsync`, `HasEntitlement` • `PurchaseProcessor`: `ProcessPurchaseAsync`, `RestoreEntitlement`, `HasEntitlement` | Thực thi theo thứ tự: Grant -> Save không thể hủy (`processedTransactionIds`, rollback nếu lưu lỗi) -> Confirm. |
| `IAnalyticsService` / `IRemoteConfigService` | `Track`, `RegisterCollector`, `UnregisterCollector` / `IsFetched`, `FetchAsync`, `TryGetOverride<T>` | Gửi song song tới nhiều collector; JSON ghi đè từ CDN được cache tại `persistentDataPath/remote_config_cache.json`. |
| `IAudioService` / `IHapticService` / `ILocalizationService` | Audio: `MasterVolume`, `MusicVolume`, `SfxVolume`, `MusicMuted`, `SfxMuted`, `PlayMusic`, `StopMusic`, `PlaySfx`, `SetSuspended` • Haptics: `Enabled`, `Play` • Localization: `CurrentLocale`, `SupportedLocales`, `LocaleChanged`, `Get`, `SetLocale` | Âm thanh tự tạm dừng khi nhận `AdVisibilityChangedMessage`; `CsvLocalizationService` đọc CSV chuẩn RFC-4180 (`LocalizationConfig`). |
| Tiện ích UI & điểm nối | `SafeAreaFitter`, `ResponsiveWidthFitter`, `BoardViewportFitter.Fit(Bounds)`, `HomePopupQueue` (`Enqueue`, `ProcessNextAsync`, `ProcessAllAsync`), `AndroidBackHandler` (`PushPopup`, `SetHomeExitHandler`, `SetGameplayPauseHandler`, `HandleBack`), `UIThemeConfig`, `DebugOverlay`, `ICrashReporter`, `IAuthService`, `ICloudSaveProvider` | Các fitter màn hình dọc `1080x2340` hỗ trợ camera 2D Ortho & 3D Perspective; `DebugOverlay` bị loại bỏ ở bản Release. |

---

## Công cụ Editor & Quy trình Build/Kiểm tra

| MenuItem Path | Class / Method | Mục đích |
|---|---|---|
| `Window/PuzzleKit/Setup & Dependency Validator` | `SetupValidatorWindow.Open()` (`SetupDependencyValidator.ValidateProject()`) | Kiểm tra các gói bắt buộc (`com.cysharp.unitask`, `jp.hadashikick.vcontainer`, `com.unity.ugui`, `com.unity.inputsystem`), danh sách tham chiếu `.asmdef` cho phép của Core Runtime/Editor, ID trùng trong `CurrencyConfig`, `ShopConfig`, `InventoryConfig`, `IapConfig`, `AdsConfig`, `EventDealConfig`, và `LocalizationConfig.CsvAsset` bị thiếu. |
| `Tools/PuzzleKit/Apply Mobile URP Defaults` | `MobileUrpSetupUtility.ApplyMobileUrpDefaults()` | Cập nhật các `RenderPipelineAsset` trong `Assets/` (`m_SupportsHDR = false`, `m_UseSRPBatcher = true`) và đặt `QualitySettings.vSyncCount = 0` cho mọi mức chất lượng. |
| `Tools/PuzzleKit/Build/Android Dev (.apk)` | `BuildPipelineScripts.BuildAndroidDev()` | Build bản Development ra `Builds/Android/Dev/<ProductName>.apk` với `PUZZLEKIT_DEBUG` qua `extraScriptingDefines`; tự tăng `bundleVersionCode` (hoàn tác nếu lỗi). |
| `Tools/PuzzleKit/Build/Android Release (.aab)` | `BuildPipelineScripts.BuildAndroidRelease()` | Build App Bundle Release ra `Builds/Android/Release/<ProductName>.aab`; chặn build nếu còn định nghĩa `PUZZLEKIT_DEBUG` hoặc `PUZZLEKIT_ALLOW_FAKE_MONETIZATION`. |
| `Tools/PuzzleKit/Build/iOS Dev` | `BuildPipelineScripts.BuildIosDev()` | Xuất Xcode project Development ra `Builds/iOS/Dev`; tự tăng `PlayerSettings.iOS.buildNumber` dạng phân chấm (hoàn tác nếu lỗi). |
| `Tools/PuzzleKit/Build/iOS Release` | `BuildPipelineScripts.BuildIosRelease()` | Xuất Xcode project Release ra `Builds/iOS/Release` với đầy đủ kiểm tra monetization guard cho bản Release. |

---

## Lưu ý thường gặp & Bất biến

- **Ranh giới không sửa Core (Zero-Core-Edit Boundary):** `PuzzleKit.Core.Runtime` chỉ được tham chiếu `UniTask`, `VContainer`, `Unity.TextMeshPro`, và `Unity.InputSystem` (`PuzzleKit.Core.Editor` chỉ được tham chiếu `PuzzleKit.Core.Runtime` và `VContainer`). Tuyệt đối không tham chiếu assembly gameplay hoặc SDK adapter từ Core; `SetupDependencyValidator` sẽ báo lỗi mọi vi phạm.
- **Guard monetization khi build Release:** `ReleaseMonetizationBuildGuard` (`IPreprocessBuildWithReport`, `IProcessSceneWithReport`) chặn mọi bản build không phải Development nếu:
  1. `PUZZLEKIT_ALLOW_FAKE_MONETIZATION` hoặc `PUZZLEKIT_DEBUG` được định nghĩa trong Player Settings,
  2. Không tồn tại bản triển khai player thật (không phải Fake) cho cả `IAdService` và `IIapService`, hoặc
  3. Có scene chứa `RootLifetimeScope` nhưng không kế thừa `RootLifetimeScope` và override `ConfigureMonetizationServices`.
  Ngoài ra, `FakeAdService`, `FakeIapService`, và `FakeConsentService` sẽ ném `InvalidOperationException` khi chạy nếu được khởi tạo trong bản build player không phải debug.
- **Đăng ký service có điều kiện:** `RootLifetimeScope.ConfigureCoreServices` chỉ đăng ký những service đã được gán đủ ScriptableObject config trong Inspector (ví dụ: `ISaveService` cần `_saveConfig`; `RewardService` cần `_rewardConfig`, `_saveConfig`, `_timeConfig`, `_currencyConfig`, và `_inventoryConfig`; `AdsManager` cần `_adsConfig`, `_saveConfig`, và `_timeConfig`; `PurchaseProcessor` cần `_iapConfig`, `_saveConfig`, `_currencyConfig`, và `_inventoryConfig`). Thiếu config sẽ âm thầm bỏ qua bước đăng ký và gây lỗi resolve của VContainer về sau.
- **Guard lưu trước khi load & gom batch:** `JsonSaveService.SaveAsync` trả về `false` nếu gọi trước khi `LoadAsync` hoàn tất (`IsLoaded == false`). Hãy bọc các thay đổi trên nhiều service (ví dụ: trừ + cộng tiền) trong `using (saveService.BeginSaveBatch())` để chỉ ghi đĩa một lần ở cuối, và luôn lắng nghe `ISaveService.StateReloaded` khi cache dữ liệu từ save (để đồng bộ sau khi `WipeAll()` hoặc reload).
- **Trì hoãn thua với `IRevivable`:** Khi session triển khai `IRevivable` và `CanRevive` là `true`, `LevelFlowController` **không** ghi nhận thua hay phát `LevelCompletedMessage` ngay khi thua; controller sẽ chuyển sang `LevelFlowState.AwaitingRevive` và chờ `AcceptReviveAsync` hoặc `DeclineReviveAsync`.

---

## Điều hướng

- [Wiki Home](Home.md)
- Các gói liên quan: [Game Editor](com.duktofn.puzzlekit-game-editor.md) · [Game Feel](com.duktofn.puzzlekit-game-feel.md) · [UI Layout](com.duktofn.puzzlekit-ui-layout.md) · [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) · [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) · [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md)
