# Codebase Index (`PuzzleKit`)

> Always consult this file before reading source files, and update it immediately after completing any task or phase.

## Status
- **Current State:** Complete and verified on Unity `6000.7.0f1` — all 5 UPM packages (`com.duktofn.puzzlekit-*` `v0.2.0`), Firebase 14.3.0 live-compiled adapter, and Casual Puzzle UI Game Feel Demo (`UIGameFeelDemo.unity`).
- **Verification:** `unity recompile` clean (`0 errors`, `0 warnings`) including live compilation against Firebase `14.3.0` (`FirebaseAnalyticsCollector`, `FirebaseCrashReporter`, `FirebaseBootstrap`), **53/53 NUnit tests passing** (`43/43` EditMode + `10/10` PlayMode), `SetupDependencyValidator.ValidateProject()` = `0 issues`, `Mobile_RPAsset` configured with Universal 3D (`[0]`) and 2D (`[1]`) renderers (HDR off, SRP Batcher on, vSync off), all 6 Demo2D & Demo3D levels verified solvable, `UIGameFeelDemo.unity` PlayMode verified (`73` rects, `0` zero-size, Pass-2 polished).
- **Published UPM (`v0.2.0`):** Published to `https://github.com/duktofn/unity-puzzle-template.git` (`v0.2.0` + per-package tags `com.duktofn.puzzlekit-{core,game-editor,adapter-levelplay,adapter-unityiap,adapter-firebase}@0.2.0`).
- **Engine & Packages:** Unity `6000.7.0f1`, URP `17.7.0`, Input System `6.7.0`, uGUI `2.7.0`, UniTask `2.5.12`, VContainer `1.20.0`, PrimeTween `1.5.3`, Unity IAP `5.6.2`, LevelPlay `9.7.1`, EDM4U `2.1.1`, plus 5 local `com.duktofn.puzzlekit-*` UPM packages (`testables: ["com.duktofn.puzzlekit-core"]`).

## Key Documentation
- `AGENTS.md` — Engineering rules (skills, 50-line rule, zero comments, guard audit, `codebase.md`, project invariants).
- `docs/TEMPLATE_SPEC.md` — Architecture spec, v1 scope, package layout, Core contracts, data schemas.
- `docs/IMPLEMENTATION_PLAN.md` — Phased implementation plan (Phases 0–9).
- `docs/NEW_GAME_CHECKLIST.md` — Step-by-step guide to spin up a new game with zero Core edits.
- `docs/decisions/` — Interview decision records (`A` through `H`).

---

## Package: `Packages/com.duktofn.puzzlekit-core` (`PuzzleKit.Core.*`)

### Assemblies
- `Runtime/PuzzleKit.Core.Runtime.asmdef` — `PuzzleKit.Core` (refs: `UniTask`, `VContainer`, `PrimeTween.Runtime`, `Unity.TextMeshPro`, `UnityEngine.UI`, `Unity.InputSystem`). Zero refs to gameplay or SDK adapters.
- `Editor/PuzzleKit.Core.Editor.asmdef` — `PuzzleKit.Core.Editor` (Editor-only; refs: `PuzzleKit.Core.Runtime`).
- `Tests/EditMode/PuzzleKit.Core.Tests.EditMode.asmdef` — EditMode NUnit suite (`nunit.framework.dll`, `Newtonsoft.Json.dll`).
- `Tests/PlayMode/PuzzleKit.Core.Tests.PlayMode.asmdef` — PlayMode NUnit suite.

### Runtime Contracts (`Runtime/Contracts/`, namespace `PuzzleKit.Core`)
- `Reactive/IReadOnlyObservableProperty.cs` — `IReadOnlyObservableProperty<out T>` (`Value`, `Subscribe`).
- `Reactive/IMessageBus.cs` — `IMessageBus : IDisposable` (`Publish<T>`, `Subscribe<T>`).
- `Boot/BootStage.cs`, `IBootTask.cs`, `ISceneNavigator.cs` — Staged boot enum (`LocalCritical`, `NetworkAndSdk`), boot task contract, scene navigation contract.
- `Services/SaveReason.cs`, `ISaveSection.cs`, `ISaveMigration.cs`, `ISaveService.cs` — Save lifecycle contracts (`State`, `LoadAsync`, `SaveAsync`, `RegisterSection`, `RequestDebouncedSave`, `WipeAll`).
- `Services/ITimeService.cs`, `IAudioService.cs`, `HapticType.cs`, `IHapticService.cs`, `ILocalizationService.cs` — Core platform & localization service contracts.
- `Levels/LevelOutcome.cs`, `LevelDescriptor.cs`, `LevelContext.cs`, `ReviveContext.cs`, `EndOfLevelsMode.cs`, `LevelManifest.cs`, `ILevelSession.cs`, `IRevivable.cs`, `IBoosterHandler.cs`, `IGameplayFactory.cs`, `ILevelDataProvider.cs` — Gameplay session & level data boundary.
- `Economy/Cost.cs`, `RewardGrant.cs`, `IEconomyService.cs`, `IInventoryService.cs`, `IRewardService.cs`, `ActiveEventDeal.cs`, `IEventDealService.cs` — Economy, inventory, decoupled rewards, and events/deals contracts.
- `Monetization/AdResult.cs`, `RemoveAdsMode.cs`, `ConsentStatus.cs`, `IAdService.cs`, `IConsentService.cs`, `ProductInfo.cs`, `PurchaseStatus.cs`, `PurchaseResult.cs`, `RestoreResult.cs`, `IIapService.cs`, `IReceiptValidator.cs` — Ads, consent, and IAP contracts.
- `Telemetry/IAnalyticsCollector.cs`, `IAnalyticsService.cs`, `IRemoteConfigService.cs` — Telemetry & remote config contracts.
- `Seams/ICrashReporter.cs`, `IAuthService.cs`, `ICloudSaveProvider.cs` — Reserved extension seams.
- `Messages/LevelCompletedMessage.cs`, `CurrencyChangedMessage.cs`, `EntitlementChangedMessage.cs`, `AdVisibilityChangedMessage.cs`, `SaveCompletedMessage.cs` — Struct bus payloads.
- `Persistence/PlayerSaveState.cs`, `LevelStatEntry.cs`, `DailyRewardSaveState.cs`, `WeeklyRewardSaveState.cs`, `DealSaveState.cs`, `SettingsSaveState.cs`, `AdSaveState.cs` — Central save DTO graph.

### Runtime Infrastructure, UI Logic & Localization (`Runtime/Infrastructure/`, `Runtime/UI/`, `Runtime/Localization/`)
- `Infrastructure/ObservableProperty.cs` — `ObservableProperty<T> : IReadOnlyObservableProperty<T>, IDisposable` (Copy-on-Write array snapshot, zero-alloc notify, late-join replay). Lifecycle: owned by state-owning service, disposed with scope.
- `Infrastructure/MessageBus.cs` — `MessageBus : IMessageBus` (reusable dispatch buffers, idempotent tokens). Lifecycle: singleton in `RootLifetimeScope`, disposed on app quit.
- `Infrastructure/BootConfig.cs`, `BootRunner.cs` — Sequential Stage 1 + parallel timeout-bounded Stage 2 (`using` disposed `CancelAfterSlim`) + Stage 3 navigation (`Home` or first-time `Gameplay`). Related: `IBootTask`, `ISaveService`, `ISceneNavigator`.
- `Infrastructure/BackgroundRetryRunner.cs` — `IDisposable` bounded background auto-retry runner for failed Stage-2 online operations (`RegisterFailed`, `RunPendingAsync`, `IsPending`, `OperationSucceeded`).
- `Infrastructure/BootTasks/SaveLoadBootTask.cs`, `SessionStartBootTask.cs`, `TimeSyncBootTask.cs`, `RemoteConfigBootTask.cs`, `RemoteLevelSyncBootTask.cs`, `ConsentAndIapBootTask.cs` — Concrete Stage 1 & Stage 2 `IBootTask`s with automatic `BackgroundRetryRunner` registration on network/SDK failure.
- `Infrastructure/SceneNavigator.cs` — `ISceneNavigator` via `SceneManager.LoadSceneAsync` + UniTask.
- `Infrastructure/RootLifetimeScope.cs`, `HomeScope.cs`, `GameplayScope.cs` — VContainer `LifetimeScope` hierarchy (`DontDestroyOnLoad` root wiring all Core services, `IBootTask`s, NoOp seams, and overridable `ConfigureMonetizationServices` / `ConfigureGameServices` hooks + disposable scene child scopes).
- `UI/SafeAreaFitter.cs`, `ResponsiveWidthFitter.cs`, `BoardViewportFitter.cs` — Portrait `1080x2340` viewport fitters (dirty-checked; `BoardViewportFitter` supports 2D Orthographic & 3D Perspective cameras with pure static math helpers).
- `UI/UIThemeConfig.cs`, `UIGameFeelPreset.cs`, `UIGameFeelPlayer.cs` — Reskinning config & PrimeTween game-feel wrappers (`Scale`, `Alpha`, `PunchScale`, `ShakeLocalPosition`, `Custom`).
- `UI/PopupPriorityConfig.cs`, `HomePopupQueue.cs`, `AndroidBackHandler.cs` — Priority-ordered one-at-a-time popup queue & contextual Back stack.
- `Localization/LocalizationConfig.cs`, `CsvLocalizationService.cs` — RFC-4180 CSV `ILocalizationService` with default-locale & `[key]` fallback and save-backed locale persistence.

### Runtime Persistence, Audio & Haptics (`Runtime/Persistence/`, `Runtime/Audio/`)
- `Persistence/SaveConfig.cs`, `SaveEnvelope.cs`, `SaveIntegrityUtility.cs`, `SaveMigrationPipeline.cs` — Config, HMAC-SHA256 + XOR/Base64 integrity, linear `k -> k+1` `JObject` migrations.
- `Persistence/JsonSaveService.cs` — `ISaveService, IDisposable` (serialized via `SemaphoreSlim`, 3-phase async snapshot, `.tmp` + `Flush(true)` + `File.Replace`/`.bak` auto-recovery, debounced save, `ISaveSection`, `WipeAll`). Lifecycle: root singleton.
- `Persistence/SaveLifecycleHook.cs` — `MonoBehaviour` auto-saving on pause/focus-loss/quit.
- `Audio/AudioConfig.cs`, `AudioService.cs` — `IAudioService, IDisposable` (`AudioMixer` dB mapping, save-synced volumes/mutes, `HashSet<string>` suspension on `AdVisibilityChangedMessage` and app backgrounding).
- `Audio/HapticService.cs` — `IHapticService` synced to `SettingsSaveState`.

### Runtime Levels (`Runtime/Levels/`)
- `LevelConfig.cs`, `LevelIndexResolver.cs`, `LevelManifestDiffer.cs` — Config, `LoopFromLevel`/`ShowComingSoon` resolver, `minClientVersion` check, SHA-256 diffing.
- `ILevelHttpClient.cs`, `UnityWebRequestLevelHttpClient.cs`, `BuiltInLevelDataProvider.cs`, `RemoteLevelSyncService.cs`, `CompositeLevelDataProvider.cs` — Atomic `persistentDataPath/LevelCache/` CDN sync with hash validation and silent built-in fallback.
- `LevelFlowState.cs`, `LevelFlowController.cs` — Orchestrates `ILevelSession`, `IRevivable` deferred-Lose flow, `IBoosterHandler`, analytics (`level_start`/`complete`/`fail`/`booster_used`), `LevelCompletedMessage`, and Win/Lose auto-saves. Lifecycle: `GameplayScope` (`IAsyncDisposable`).

### Runtime Time & Economy (`Runtime/Time/`, `Runtime/Economy/`)
- `Time/ITimeHttpProbe.cs`, `UnityWebRequestTimeProbe.cs`, `IMonotonicClock.cs`, `UnityMonotonicClock.cs`, `TimeConfig.cs`, `AuthoritativeTimeService.cs` — HTTPS `Date`+`Age` sync anchored to monotonic clock (tamper-immune, offline unverified state).
- `Economy/CurrencyDefinition.cs`, `CurrencyConfig.cs`, `ShopBundleDefinition.cs`, `ShopConfig.cs`, `ItemDefinition.cs`, `InventoryConfig.cs`, `EconomyService.cs`, `InventoryService.cs` — Dual-currency wallet (`Gem -> Coin` only), remote price overrides, string-ID inventory, `ObservableProperty` state, analytics & transaction saves.
- `Economy/WeeklyDayReward.cs`, `RewardConfig.cs`, `RewardService.cs` — Independent Daily & Weekly systems gated by `ITimeService.IsTimeVerified`, with Weekly streak recovery (`TryRecoverWeeklyStreak`).
- `Economy/EventDealDefinition.cs`, `EventDealConfig.cs`, `EventDealService.cs` — Fixed UTC windows & personal unlock countdowns with remote config overrides.

### Runtime Monetization, Telemetry, Seams & Debug (`Runtime/Monetization/`, `Runtime/Telemetry/`, `Runtime/Seams/`, `Runtime/Debug/`)
- `Monetization/RewardedPlacementConfig.cs`, `AdsConfig.cs`, `FakeAdService.cs`, `FakeConsentService.cs`, `AdsManager.cs` — Enforces `minLevel`, `firstAdDelay`, cooldowns, daily caps, `RemoveAdsMode`, `AdVisibilityChangedMessage`, zero-reward-on-early-close, and ad analytics.
- `Monetization/IapProductDefinition.cs`, `IapConfig.cs`, `NoOpReceiptValidator.cs`, `PurchaseProcessor.cs`, `FakeIapService.cs` — Enforces Grant → await Save (`processedTransactionIds`) → Confirm idempotent purchase flow.
- `Telemetry/AnalyticsEventRecord.cs`, `AnalyticsService.cs`, `EditorConsoleAnalyticsCollector.cs`, `SessionTracker.cs` — Multi-collector fan-out, ring buffer, 30s background session split.
- `Telemetry/RemoteConfigData.cs`, `RemoteConfigService.cs` — Static CDN JSON overrides with local cache fallback.
- `Seams/NoOpCrashReporter.cs`, `NoOpAuthService.cs`, `NoOpCloudSaveProvider.cs` — Default v1 no-op seams.
- `Debug/DebugOverlay.cs` — IMGUI QA overlay (`#if PUZZLEKIT_DEBUG || DEVELOPMENT_BUILD`, stripped in Release).

### Core Editor (`Editor/`, namespace `PuzzleKit.Core.Editor`)
- `ValidationIssue.cs`, `SetupDependencyValidator.cs`, `SetupValidatorWindow.cs` — Manifest dependency check, Core `.asmdef` zero-edit boundary check, duplicate config ID check (`Window > PuzzleKit > Setup & Dependency Validator`).
- `BuildPipelineScripts.cs` — Android (`.apk`/`.aab`) & iOS Dev/Release builds (`NamedBuildTarget`, auto version/build bump, `ValidateReleaseMonetizationGuard`).
- `MobileUrpSetupUtility.cs` — `Tools > PuzzleKit > Apply Mobile URP Defaults` (HDR off, SRP Batcher on, zero URP asmdef coupling).

### Core Tests (`Tests/`)
- `Tests/EditMode/ReactiveAndBootTests.cs`, `BootTasksAndRetryTests.cs`, `UiLogicAndLocalizationTests.cs`, `SaveSystemTests.cs`, `LevelSyncAndFlowTests.cs`, `EconomyTimeRewardsEventsTests.cs`, `MonetizationAndTelemetryTests.cs` (43 EditMode test cases).
- `Tests/PlayMode/CorePlayModeSmokeTests.cs` (4 PlayMode smoke tests).

---

## Packages: SDK Adapters (`Packages/com.duktofn.puzzlekit-adapter-*`)
- `com.duktofn.puzzlekit-adapter-levelplay/Runtime/` (`PUZZLEKIT_LEVELPLAY`, LevelPlay `>=9.5.0`): `LevelPlayConfig.cs`, `LevelPlayConsentService.cs` (`IConsentService`), `LevelPlayAdService.cs` (`IAdService`, SDK 9.5+ per-ad ILRD, zero-reward-on-early-close, `DestroyAd()`).
- `com.duktofn.puzzlekit-adapter-unityiap/Runtime/` (`PUZZLEKIT_UNITYIAP`, Unity IAP `>=5.0.0`): `UnityIapAdapter.cs` (`IIapService` via `StoreController`, `PurchaseProcessor` Grant→Save→Confirm, iOS `RestoreTransactions`), `UnityIapReceiptValidator.cs` (`IReceiptValidator`, Google Play `CrossPlatformValidator` + server hook).
- `com.duktofn.puzzlekit-adapter-firebase/Runtime/` (`PUZZLEKIT_FIREBASE` or auto-detected `com.google.firebase.{app,analytics,crashlytics}` `>=12.0.0`, live-verified on `14.3.0`): `FirebaseBootstrap.cs`, `FirebaseAnalyticsCollector.cs` (`IAnalyticsCollector`), `FirebaseCrashReporter.cs` (`ICrashReporter`).

---

## Package: `Packages/com.duktofn.puzzlekit-game-editor` (`PuzzleKit.GameEditor`)
- `Editor/PuzzleKit.GameEditor.Editor.asmdef` (Editor-only; refs `PuzzleKit.Core.Runtime`, `PuzzleKit.Core.Editor`, `UniTask`).
- `Editor/Contracts/LevelDocument.cs`, `IGameLevelEditorModule.cs`, `SolverResult.cs`, `ILevelSolver.cs`, `IGameConfigTab.cs`, `PublishBundle.cs`, `PublishResult.cs`, `ILevelPublisher.cs`.
- `Editor/LocalFolderLevelPublisher.cs`, `BatchSolverReport.cs`, `BatchSolverRunner.cs`, `GameEditorWorkspace.cs`, `PuzzleKitGameEditorWindow.cs` (`Window > PuzzleKit > Game Editor`, `Assets/`-only writes, `TypeCache` discovery, Levels + Shared Config + Custom tabs, 1-click Playtest, async batch solver, CDN publish).

---

## Project (`Project/Assets/`)
- `Starter/Localization/starter_localization.csv` — EN + VI starter localization table (25 keys).
- `Starter/Audio/PuzzleKitAudioMixer.mixer` — 3-group AudioMixer (`Master`, `Music`, `SFX`).
- `Starter/Configs/*.asset` — 16 starter ScriptableObject configs (`BootConfig`, `SaveConfig`, `AudioConfig` wired to mixer, `LevelConfig`, `TimeConfig`, `CurrencyConfig`, `ShopConfig`, `InventoryConfig`, `RewardConfig`, `EventDealConfig`, `AdsConfig`, `IapConfig`, `LocalizationConfig` wired to `starter_localization.csv` + `en`/`vi`, `UIThemeConfig`, `UIGameFeelPreset`, `PopupPriorityConfig`).
- `Starter/Runtime/` (`PuzzleKit.Starter.Runtime`) & `Starter/Editor/` (`PuzzleKit.Starter.Editor`) — Casual Puzzle UI Game Feel Demo: `CasualPalette.cs`, `UIButtonJuice.cs`, `UIGameFeelDemoController.cs`, `UIGameFeelDemoSceneBuilder.cs` (`Tools/PuzzleKit/Build UI Game Feel Demo Scene`), procedural 9-sliced sprites (`Starter/UI/Sprites/RoundedCard.png`, `RoundedPill.png`), and `Starter/Scenes/UIGameFeelDemo.unity`.
- `Demo2D/` (`PuzzleKit.Demo2D.Runtime`, `PuzzleKit.Demo2D.Editor`, `PuzzleKit.Demo2D.Tests`) — 2D Orthographic Lights-Out puzzle: `LightsOutLevelData.cs`, `LightsOutBoardLogic.cs`, `Demo2DLevelSession.cs` (`ILevelSession`, `IRevivable`, `IBoosterHandler`), `Demo2DGameplayFactory.cs`, `Demo2DBoardView.cs`, `Demo2DLevelEditorModule.cs`, `Demo2DLevelSolver.cs`, `Levels/levels_manifest.json` + `level_001..003.json`, `Tests/Demo2DIntegrationTests.cs` (3 PlayMode integration tests).
- `Demo3D/` (`PuzzleKit.Demo3D.Runtime`, `PuzzleKit.Demo3D.Editor`, `PuzzleKit.Demo3D.Tests`) — 3D Perspective Stack Color Sort puzzle: `StackColumnData.cs`, `StackSortLevelData.cs`, `StackSortBoardLogic.cs`, `Demo3DLevelSession.cs` (`ILevelSession`, `IRevivable`, `IBoosterHandler`), `Demo3DGameplayFactory.cs`, `Demo3DBoardView.cs`, `Demo3DLevelEditorModule.cs`, `Demo3DLevelSolver.cs`, `Levels/levels_manifest.json` + `level_001..003.json`, `Tests/Demo3DIntegrationTests.cs` (3 PlayMode integration tests).
- `Settings/` — `Mobile_RPAsset.asset` configured with Universal 3D (`Mobile_Renderer.asset`, index 0) and 2D (`Mobile_Renderer2D.asset`, index 1) renderers, HDR off, SRP Batcher on.
- `Scenes/` — Default starter scene (UI Layouts intentionally skipped).
