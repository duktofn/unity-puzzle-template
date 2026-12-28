# PuzzleKit Core (`com.duktofn.puzzlekit-core`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-core.md)

Reusable mobile puzzle game foundation providing VContainer DI scopes, staged boot, crash-safe JSON persistence, level flow/CDN sync, economy/rewards/deals, monetization orchestration, audio/haptics/localization, viewport fitters, and Release build guards.

## Package Info & Installation

| Field | Value |
|---|---|
| **Package ID** | `com.duktofn.puzzlekit-core` |
| **Version** | `0.3.0` |
| **Unity** | `6000.7` (`6000.7.0f1` LTS, IL2CPP) |
| **Assemblies** | `PuzzleKit.Core.Runtime` (`PuzzleKit.Core`), `PuzzleKit.Core.Editor` (`PuzzleKit.Core.Editor`) |
| **Declared Dependencies** | `com.unity.inputsystem` (`6.7.0`), `com.unity.nuget.newtonsoft-json` (`3.2.2`), `com.unity.ugui` (`2.7.0`) |
| **Required Peer Packages** | `com.cysharp.unitask` (`2.5.12`), `jp.hadashikick.vcontainer` (`1.20.0`) |

Add to `Packages/manifest.json`:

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

## Quickstart

### 1. Subclass `RootLifetimeScope` in Your Boot Scene

Attach your subclass to a root GameObject in the Boot scene (`DontDestroyOnLoad` is handled automatically) and assign the required ScriptableObject configs (`BootConfig`, `SaveConfig`, `LevelConfig`, `CurrencyConfig`, `InventoryConfig`, `TimeConfig`, `AdsConfig`, `IapConfig`, etc.) in the Inspector.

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

Run `BootRunner.RunAsync(ct)` from your Boot scene entry point to execute Stage 1 (`BootStage.LocalCritical`) sequentially, Stage 2 (`BootStage.NetworkAndSdk`) in parallel under `BootConfig.NetworkStageTimeoutSeconds`, kick off `BackgroundRetryRunner` for any timed-out/failed Stage 2 tasks, and navigate to `BootConfig.HomeSceneName` (or `GameplaySceneName` on first launch when `FirstTimeDirectToLevel1` is enabled).

### 2. Implement the Gameplay Boundary (`ILevelSession` & `IGameplayFactory`)

Implement `ILevelSession` (plus optional `IRevivable` and `IBoosterHandler`) in your game assembly referencing `PuzzleKit.Core.Runtime`:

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

### 3. Register `LevelFlowController` in a `GameplayScope` Subclass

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

Call `LevelFlowController.StartCurrentLevelAsync(ct)` or `StartLevelByIndexAsync(index, ct)`. Subscribe to `StateChanged`, `ReviveOffered`, `LevelFinished`, and `ComingSoonReached`. When `ReviveOffered` fires (`LevelFlowState.AwaitingRevive`), resolve it via `AcceptReviveAsync(source, ct)` or `DeclineReviveAsync(ct)`.

### 4. Persist Game-Specific Data with `ISaveSection`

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

Register the section with `ISaveService.RegisterSection(section)` (unregister on scope teardown via `UnregisterSection(sectionKey)`). If `ISaveService.IsLoaded` is already `true` when registered, `JsonSaveService` immediately hydrates the section from `State.customSections`.

---

## Core Systems & Extension Points Reference

### DI, Boot & Messaging

| Type | Key Members | Notes |
|---|---|---|
| `RootLifetimeScope` | `ConfigureCoreServices`, `ConfigureMonetizationServices`, `ConfigureGameServices` | `DontDestroyOnLoad` root scope; conditionally registers services based on assigned ScriptableObject configs. |
| `HomeScope` | `ConfigureHomeServices` | Registers scoped `HomePopupQueue` with optional `PopupPriorityConfig`. |
| `GameplayScope` | `ConfigureGameplayServices` | Disposable child scope for scene-local gameplay services. |
| `BootRunner` | `Progress`, `IsCompleted`, `ResolvedNextScene`, `RunAsync(ct)`, `ResolveNextScene()` | Runs `BootStage.LocalCritical` sequentially, then `BootStage.NetworkAndSdk` in parallel with timeout. |
| `IBootTask` | `Stage`, `Order`, `ExecuteAsync(ct)` | Built-ins: `SaveLoadBootTask`, `SessionStartBootTask`, `TimeSyncBootTask`, `RemoteConfigBootTask`, `RemoteLevelSyncBootTask`, `ConsentAndIapBootTask`. |
| `BackgroundRetryRunner` | `RegisterFailed`, `RunPendingAsync`, `IsPending`, `OperationSucceeded` | Retries failed Stage 2 tasks in background without blocking boot. |
| `IMessageBus` / `MessageBus` | `Publish<T>(in T)`, `Subscribe<T>(Action<T>)` | Struct messages: `LevelCompletedMessage`, `CurrencyChangedMessage`, `EntitlementChangedMessage`, `AdVisibilityChangedMessage`, `SaveCompletedMessage`. |
| `IReadOnlyObservableProperty<T>` / `ObservableProperty<T>` | `Value`, `Subscribe(listener, notifyImmediately = true)` | Copy-on-write snapshot notifications with late-join replay. |

### Persistence (`ISaveService` & `JsonSaveService`)

| Type | Key Members | Notes |
|---|---|---|
| `ISaveService` | `IsLoaded`, `State`, `StateReloaded`, `LoadAsync`, `SaveAsync` (`UniTask<bool>`), `SaveImmediate`, `BeginSaveBatch`, `RegisterSection`, `UnregisterSection`, `RequestDebouncedSave`, `WipeAll` | Crash-safe `.tmp` + `Flush(true)` + `File.Replace`/`.bak` recovery; HMAC-SHA256 + optional XOR obfuscation via `SaveConfig`. |
| `ISaveSection` | `SectionKey`, `SerializeJson`, `DeserializeJson`, `ResetToDefault` | Per-game isolated payload stored inside `PlayerSaveState.customSections`. |
| `ISaveMigration` | `FromVersion`, `ToVersion`, `Migrate(JObject root)` | Register as `ISaveMigration` in DI; executed linearly `k -> k+1` by `SaveMigrationPipeline`. |
| `SaveLifecycleHook` | Auto-attached by `RootLifetimeScope` | Triggers `SaveImmediate(SaveReason.AppPause/AppQuit)`, `SessionTracker` split, and `ITimeService.SyncAsync` on resume. |

### Levels & Gameplay Flow

| Type | Key Members | Notes |
|---|---|---|
| `ILevelSession` | `Completed`, `LoadAsync`, `StartLevel`, `Pause`, `Resume`, `RestartAsync`, `DisposeAsync` | Core gameplay boundary; emits `LevelOutcome(isWin, moves, durationSeconds, boostersUsed)`. |
| `IRevivable` | `CanRevive`, `TryReviveAsync(ReviveContext, ct)` | Optional on session; defers Lose commit until revive accepted/declined/failed. |
| `IBoosterHandler` | `CanUseBooster(boosterId)`, `TryUseBoosterAsync(boosterId, ct)` | Optional on session; coordinates with `IInventoryService` and tracks `booster_used`. |
| `IGameplayFactory` | `CreateSessionAsync(LevelDescriptor, ct)` | Game-implemented factory resolving sessions per level. |
| `LevelFlowController` | `State`, `CurrentDescriptor`, `CurrentLevelIndex`, `CurrentSession`, `StartCurrentLevelAsync`, `StartLevelByIndexAsync`, `Pause`, `Resume`, `RestartAsync`, `TryUseBoosterAsync`, `AcceptReviveAsync`, `DeclineReviveAsync` | States: `Idle`, `Loading`, `Playing`, `Paused`, `AwaitingRevive`, `Completed`, `ComingSoon`. |
| `ILevelDataProvider` | `GetManifestAsync`, `LoadLevelJsonAsync` | Backed by `CompositeLevelDataProvider` (`RemoteLevelSyncService` CDN cache with silent fallback to `BuiltInLevelDataProvider` under `StreamingAssets/<builtInLevelsSubfolder>/`). |

### Economy, Time, Monetization, Telemetry & Platform

| Type | Key Members | Notes |
|---|---|---|
| `ITimeService` | `IsTimeVerified`, `UtcNow`, `DebugOffset`, `SyncAsync` | `AuthoritativeTimeService` anchors HTTPS `Date`+`Age` to `IMonotonicClock`. |
| `IEconomyService` | `GetBalance`, `CanAfford`, `TrySpend`, `Grant`, `SetBalance`, `ObserveBalance` | Dual-currency wallet (`CurrencyConfig`, `ShopConfig`), remote price overrides. |
| `IInventoryService` | `GetCount`, `Add`, `TryConsume`, `SetCount`, `ObserveCount` | String-ID item counts (`InventoryConfig`). |
| `IRewardService` | `IsDailyEnabled`, `IsWeeklyEnabled`, `CanClaimDaily`, `CanClaimWeekly`, `CanRecoverWeeklyStreak`, `WeeklyStreakDay`, `ClaimDaily`, `ClaimWeekly`, `TryRecoverWeeklyStreak` | Time-verified Daily & Weekly rewards (`RewardConfig`). |
| `IEventDealService` | `GetActiveDeals`, `TryUnlockPersonalDeal`, `MarkDealClaimed` | Fixed UTC windows and personal unlock countdowns (`EventDealConfig`). |
| `IAdService` / `AdsManager` | `AdsManager`: `HasRemoveAds`, `RefreshBanner`, `ShowInterstitialAsync`, `ShowRewardedAsync`, `SessionInterstitialCount`, `SessionRewardedCount` | Enforces `AdsConfig` min level, first-ad delay, cooldowns, daily caps, and `RemoveAdsMode`. |
| `IConsentService` | `RequiresPrivacyOptions`, `Status`, `RequestConsentAsync`, `ShowPrivacyOptionsAsync` | Runs before ad init via `ConsentAndIapBootTask`. |
| `IIapService` / `PurchaseProcessor` | `IIapService`: `IsInitialized`, `InitializeAsync`, `GetProduct`, `PurchaseAsync`, `RestorePurchasesAsync`, `HasEntitlement` • `PurchaseProcessor`: `ProcessPurchaseAsync`, `RestoreEntitlement`, `HasEntitlement` | Enforces Grant -> uncanceled Save (`processedTransactionIds`, rollback on save fail) -> Confirm. |
| `IAnalyticsService` / `IRemoteConfigService` | `Track`, `RegisterCollector`, `UnregisterCollector` / `IsFetched`, `FetchAsync`, `TryGetOverride<T>` | Multi-collector fan-out; CDN JSON overrides cached to `persistentDataPath/remote_config_cache.json`. |
| `IAudioService` / `IHapticService` / `ILocalizationService` | Audio: `MasterVolume`, `MusicVolume`, `SfxVolume`, `MusicMuted`, `SfxMuted`, `PlayMusic`, `StopMusic`, `PlaySfx`, `SetSuspended` • Haptics: `Enabled`, `Play` • Localization: `CurrentLocale`, `SupportedLocales`, `LocaleChanged`, `Get`, `SetLocale` | Audio auto-suspends on `AdVisibilityChangedMessage`; `CsvLocalizationService` loads RFC-4180 CSV (`LocalizationConfig`). |
| UI Helpers & Seams | `SafeAreaFitter`, `ResponsiveWidthFitter`, `BoardViewportFitter.Fit(Bounds)`, `HomePopupQueue` (`Enqueue`, `ProcessNextAsync`, `ProcessAllAsync`), `AndroidBackHandler` (`PushPopup`, `SetHomeExitHandler`, `SetGameplayPauseHandler`, `HandleBack`), `UIThemeConfig`, `DebugOverlay`, `ICrashReporter`, `IAuthService`, `ICloudSaveProvider` | Portrait `1080x2340` viewport fitters support 2D Ortho & 3D Perspective cameras; `DebugOverlay` is stripped in Release. |

---

## Editor Tools & Build/Validation Workflows

| MenuItem Path | Class / Method | Purpose |
|---|---|---|
| `Window/PuzzleKit/Setup & Dependency Validator` | `SetupValidatorWindow.Open()` (`SetupDependencyValidator.ValidateProject()`) | Checks required packages (`com.cysharp.unitask`, `jp.hadashikick.vcontainer`, `com.unity.ugui`, `com.unity.inputsystem`), Core Runtime/Editor `.asmdef` reference allowlists, duplicate IDs in `CurrencyConfig`, `ShopConfig`, `InventoryConfig`, `IapConfig`, `AdsConfig`, `EventDealConfig`, and missing `LocalizationConfig.CsvAsset`. |
| `Tools/PuzzleKit/Apply Mobile URP Defaults` | `MobileUrpSetupUtility.ApplyMobileUrpDefaults()` | Updates `Assets/`-scoped `RenderPipelineAsset`s (`m_SupportsHDR = false`, `m_UseSRPBatcher = true`) and sets `QualitySettings.vSyncCount = 0` across all quality levels. |
| `Tools/PuzzleKit/Build/Android Dev (.apk)` | `BuildPipelineScripts.BuildAndroidDev()` | Development build to `Builds/Android/Dev/<ProductName>.apk` with `PUZZLEKIT_DEBUG` via `extraScriptingDefines`; increments `bundleVersionCode` (rolls back on failure). |
| `Tools/PuzzleKit/Build/Android Release (.aab)` | `BuildPipelineScripts.BuildAndroidRelease()` | Release App Bundle to `Builds/Android/Release/<ProductName>.aab`; blocks if `PUZZLEKIT_DEBUG` or `PUZZLEKIT_ALLOW_FAKE_MONETIZATION` is defined. |
| `Tools/PuzzleKit/Build/iOS Dev` | `BuildPipelineScripts.BuildIosDev()` | Development Xcode project to `Builds/iOS/Dev`; increments dotted `PlayerSettings.iOS.buildNumber` (rolls back on failure). |
| `Tools/PuzzleKit/Build/iOS Release` | `BuildPipelineScripts.BuildIosRelease()` | Release Xcode project to `Builds/iOS/Release` with full Release monetization guard enforcement. |

---

## Common Pitfalls & Invariants

- **Zero-Core-Edit Boundary:** `PuzzleKit.Core.Runtime` may only reference `UniTask`, `VContainer`, `Unity.TextMeshPro`, and `Unity.InputSystem` (`PuzzleKit.Core.Editor` may only reference `PuzzleKit.Core.Runtime` and `VContainer`). Never reference gameplay or SDK adapter assemblies from Core; `SetupDependencyValidator` flags any violation.
- **Release Monetization Build Guard:** `ReleaseMonetizationBuildGuard` (`IPreprocessBuildWithReport`, `IProcessSceneWithReport`) blocks every non-Development build if:
  1. `PUZZLEKIT_ALLOW_FAKE_MONETIZATION` or `PUZZLEKIT_DEBUG` is defined in Player Settings,
  2. No compiled non-Fake player implementations of both `IAdService` and `IIapService` exist, or
  3. Any scene contains a `RootLifetimeScope` that does not subclass `RootLifetimeScope` and override `ConfigureMonetizationServices`.
  In addition, `FakeAdService`, `FakeIapService`, and `FakeConsentService` throw `InvalidOperationException` at runtime if constructed in a non-debug player build.
- **Conditional Service Registration:** `RootLifetimeScope.ConfigureCoreServices` only registers services whose required ScriptableObject configs are assigned in the Inspector (for example, `ISaveService` requires `_saveConfig`; `RewardService` requires `_rewardConfig`, `_saveConfig`, `_timeConfig`, `_currencyConfig`, and `_inventoryConfig`; `AdsManager` requires `_adsConfig`, `_saveConfig`, and `_timeConfig`; `PurchaseProcessor` requires `_iapConfig`, `_saveConfig`, `_currencyConfig`, and `_inventoryConfig`). Missing configs silently skip registration and cause VContainer resolution errors downstream.
- **Save Pre-Load Guard & Batching:** `JsonSaveService.SaveAsync` returns `false` if called before `LoadAsync` completes (`IsLoaded == false`). Wrap multi-service mutations (e.g., spend + grant) in `using (saveService.BeginSaveBatch())` so only one disk write runs at the end, and always subscribe to `ISaveService.StateReloaded` when caching save-backed state (so `WipeAll()` or reload stays in sync).
- **Deferred Lose on `IRevivable`:** When a session implements `IRevivable` and `CanRevive` is `true`, `LevelFlowController` does **not** record a loss or publish `LevelCompletedMessage` on lose; it transitions to `LevelFlowState.AwaitingRevive` and waits for `AcceptReviveAsync` or `DeclineReviveAsync`.

---

## Navigation

- [Wiki Home](Home.md)
- Related Packages: [Game Editor](com.duktofn.puzzlekit-game-editor.md) · [Game Feel](com.duktofn.puzzlekit-game-feel.md) · [UI Layout](com.duktofn.puzzlekit-ui-layout.md) · [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) · [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) · [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md)
