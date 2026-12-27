# New Game Checklist (`PuzzleKit`)

Spin up a new portrait mobile puzzle game (`1080x2340`, Unity `6000.7.0f1`, IL2CPP) on `com.duktofn.puzzlekit-core` with **zero edits to `Packages/com.duktofn.puzzlekit-core`**.

---

## 1. UPM & Dependencies

- [ ] Reference `com.duktofn.puzzlekit-core` (`PuzzleKit.Core.Runtime`, `PuzzleKit.Core.Editor`), optional `com.duktofn.puzzlekit-game-feel` (`PuzzleKit.GameFeel.Runtime`), `com.duktofn.puzzlekit-game-editor`, and required adapters (`com.duktofn.puzzlekit-adapter-levelplay`, `com.duktofn.puzzlekit-adapter-unityiap`, `com.duktofn.puzzlekit-adapter-firebase`) in `Project/Packages/manifest.json` via Git URL or `file:`.
- [ ] Verify external runtime dependencies in `manifest.json`:
  - `com.cysharp.unitask` (`UniTask`, required by Core)
  - `jp.hadashikick.vcontainer` (`VContainer`, required by Core)
  - `com.kyrylokuzyk.primetween` (`PrimeTween`, scoped npm registry `https://registry.npmjs.org`, scope `com.kyrylokuzyk` — required only if using `com.duktofn.puzzlekit-game-feel`)
  - `com.unity.nuget.newtonsoft-json` (declared by `com.duktofn.puzzlekit-core`)
- [ ] Install SDK UPM packages as needed: `com.unity.services.levelplay` (v9.5+ auto-defines `PUZZLEKIT_LEVELPLAY`), `com.unity.purchasing` (v5.0+ auto-defines `PUZZLEKIT_UNITYIAP`), Firebase `.tgz` packages (`com.google.firebase.app`/`analytics`/`crashlytics` v12+ auto-define `PUZZLEKIT_FIREBASE_*`).
- [ ] Keep external raw art/animation outside template packages and Git under root `Art/` and `Anim/`.
- [ ] Run the **Setup & Dependency Validator** (`PuzzleKit.Core.Editor`) and resolve all missing package or config errors.

---

## 2. Rendering & Viewport

- [ ] Select the game's default renderer on the single lightweight mobile URP asset (`HDR off`, `60 FPS` target): **2D Renderer** (orthographic) or **Universal 3D Renderer** (perspective).
- [ ] Configure UI Canvas Scaler to `Scale With Screen Size` (`1080x2340`, `Expand`) with a full-bleed background outside the safe area.
- [ ] Attach `SafeAreaFitter` to the safe-area UI root `RectTransform`.
- [ ] Attach `ResponsiveWidthFitter` (`_maxWidth`, default `1120`) to tablet-constrained HUD/menu/popup containers.
- [ ] Attach `BoardViewportFitter` to the gameplay camera controller and call `Fit(Bounds boardBounds)` after board layout; tune `_normalizedViewport` and `_padding` for top/bottom HUD clearance (supports both Orthographic 2D and Perspective 3D cameras).

---

## 3. Gameplay Assembly & Contracts

- [ ] Create an isolated game assembly (e.g., `Assets/<Game>/Game.<Name>.asmdef`) referencing `PuzzleKit.Core.Runtime`, `UniTask`, and `VContainer` (plus `PuzzleKit.GameFeel.Runtime` if using game-feel presets or currency FX). Never reference `com.duktofn.puzzlekit-core` in reverse or edit Core files.
- [ ] Implement `ILevelSession` (`IAsyncDisposable`, `Completed` event emitting `LevelOutcome`, `LoadAsync`, `StartLevel`, `Pause`, `Resume`, `RestartAsync`).
- [ ] Implement optional gameplay contracts on the session only if used:
  - `IRevivable` (`CanRevive`, `TryReviveAsync`) — keep session alive on Lose until revive is declined/unavailable/failed.
  - `IBoosterHandler` (`CanUseBooster`, `TryUseBoosterAsync`).
- [ ] Implement `IGameplayFactory` (`CreateSessionAsync(LevelDescriptor, CancellationToken)`).
- [ ] Subclass `GameplayScope` in the gameplay scene and override `ConfigureGameplayServices(IContainerBuilder)` to register scene-local gameplay presenters/controllers.
- [ ] Subclass `RootLifetimeScope` in the Boot scene (`DontDestroyOnLoad`):
  - Override `ConfigureMonetizationServices(IContainerBuilder)` to register concrete `IAdService`, `IConsentService`, `IIapService`, `IReceiptValidator`, and `IAnalyticsCollector` adapters (Editor/Dev may fall back to `FakeAdService`, `FakeIapService`, `FakeConsentService`, `EditorConsoleAnalyticsCollector`; Release builds must override this hook and wire real adapters).
  - Override `ConfigureGameServices(IContainerBuilder)` to register `IGameplayFactory`, any custom per-game `ISaveSection`, and optional `ICrashReporter` / game-specific services.

---

## 4. Data, Levels & Configs

- [ ] Copy/customize `Assets/Starter/` configs (never commit secrets or ad/IAP IDs inside `com.duktofn.puzzlekit-core`):
  - Core & Persistence: `BootConfig` (`_homeSceneName`, `_gameplaySceneName`, `_firstTimeDirectToLevel1`, `_networkStageTimeoutSeconds`), `SaveConfig` (`_fileName`, `_currentSchemaVersion`, `_enableObfuscation`, `_obfuscationKey`), `AudioConfig`, `TimeConfig`.
  - Economy & Meta: `CurrencyConfig`, `InventoryConfig`, `ShopConfig`, `RewardConfig` (toggle Daily/Weekly independently, Streak Recovery), `EventDealConfig`.
  - UI & Feel: `UIThemeConfig`, `PopupPriorityConfig`, and `UIGameFeelPreset` (from `com.duktofn.puzzlekit-game-feel` if installed).
  - Levels: `LevelConfig` (`builtInLevelsSubfolder`, `remoteManifestUrl`, `defaultEndOfLevelsMode`, `defaultLoopFromIndex`).
- [ ] Place built-in level JSONs and `levels_manifest.json` under `Assets/StreamingAssets/<builtInLevelsSubfolder>/` (default `Levels`).
- [ ] Configure `LocalizationConfig` (`_defaultLocale`, `_csvAsset` with `EN` / `VI` columns, and per-locale `TMP_FontAsset` fallback entries) for `CsvLocalizationService`.
- [ ] Author and validate levels & configs in the **Unified Game Editor** (`com.duktofn.puzzlekit-game-editor`):
  - Use the Levels tab for ordering, schema validation, 1-click Playtest, and bulk JSON Export/Import.
  - Optionally implement `IGameLevelEditorModule` (custom inspector/payload), `ILevelSolver` (async batch solvability check), and `IGameConfigTab` in an Editor assembly referencing `PuzzleKit.GameEditor.Editor`.
- [ ] Configure Static CDN publishing (`ILevelPublisher`) for `levels_manifest.json` (`minClientVersion` gate) + `remote_config.json`, and verify offline fallback to cached (`persistentDataPath`) / `StreamingAssets` levels.

---

## 5. Monetization & Privacy

- [ ] Configure **LevelPlay** (`com.unity.services.levelplay` + `PuzzleKit.Adapters.LevelPlay`): set game App Keys / Ad Unit IDs in game-side adapter config (outside Core).
- [ ] Configure `AdsConfig`: `interstitialMinLevel`, `firstAdDelaySeconds`, `cooldownBetweenInterstitialsSeconds`, `cooldownAfterRewardedSeconds`, `interstitialTriggers`, `rewardedPlacements` (with daily caps/cooldowns), and `bannerEnabled`.
- [ ] Configure Privacy & Consent (`IConsentService` executed before Ads init):
  - iOS ATT prompt description (`NSUserTrackingUsageDescription`) and GDPR/UMP flow.
  - Settings Privacy Options button wired to `IConsentService.RequiresPrivacyOptions` / `ShowPrivacyOptionsAsync`.
  - Set `AdsConfig.childDirected` (`false` General Audience default; enable only for COPPA).
- [ ] Configure **Unity IAP v5** (`com.unity.purchasing` + `PuzzleKit.Adapters.UnityIAP` using `StoreController`):
  - Populate `IapConfig` (`IapProductDefinition`: `productId`, `storeIdGoogle`, `storeIdApple`, `isConsumable`, `isRemoveAds`, `grants`).
  - Match `AdsConfig.removeAdsProductId` to the non-consumable Remove Ads `productId` and choose `RemoveAdsMode` (`DisableForcedAdsOnly` or `AdFreeWithRewardCaps`).
  - Wire the mandatory iOS **Restore Purchases** button to `IIapService.RestorePurchasesAsync` and verify `PurchaseProcessor` grant → `await SaveAsync` → confirm flow + `IReceiptValidator`.
- [ ] Install Firebase `.tgz` packages (`com.google.firebase.app`, `com.google.firebase.analytics`, `com.google.firebase.crashlytics` `>=12.0.0`); `PuzzleKit.Adapters.Firebase.asmdef` automatically activates per-module `versionDefines` (`PUZZLEKIT_FIREBASE_APP`, `PUZZLEKIT_FIREBASE_ANALYTICS`, `PUZZLEKIT_FIREBASE_CRASHLYTICS`) without requiring a manual global `PUZZLEKIT_FIREBASE` scripting define.

---

## 6. Pre-Release Gate

- [ ] Run all **EditMode** and **PlayMode** tests (`PuzzleKit.Core.Tests.EditMode`, `PuzzleKit.Core.Tests.PlayMode`, `PuzzleKit.GameFeel.Tests.PlayMode` if installed, and game-specific smoke tests) and confirm 100% pass.
- [ ] Run the **Setup & Dependency Validator** cleanly with zero errors.
- [ ] Build via the Android (`.aab`/`.apk`) / iOS (Xcode) **Release Build Scripts** (auto-bumps `versionCode`/`buildNumber`) and verify:
  - `PUZZLEKIT_DEBUG` and `DEVELOPMENT_BUILD` are **not** defined (`DebugOverlay` and `EditorConsoleAnalyticsCollector` stripped).
  - No `FakeAdService`, `FakeIapService`, or `FakeConsentService` is wired in the Release build (build script must fail if any Fake Ads/IAP service is bound).
- [ ] Verify Zero-Core-Edit invariant:
  ```sh
  git diff Packages/com.duktofn.puzzlekit-core
  ```
  Output must be empty.
