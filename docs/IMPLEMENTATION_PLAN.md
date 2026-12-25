# Implementation Plan (`PuzzleKit`)

Every phase is independently runnable and testable. After completing each phase:
1. Run verification checks (compilation + automated tests + Editor/PlayMode smoke check).
2. Update `codebase.md` with new files, assemblies, and interfaces.
3. **STOP** and wait for user review/approval before starting the next phase.

---

## Phase 0: Repo Scaffolding, UPM Packages & Dependencies
- **Goal:** Establish clean UPM package layout, verify Unity 6.7 compatibility of core third-party packages, and enforce assembly boundaries from day one.
- **Deliverables:**
  - Verify & add `UniTask`, `VContainer`, and `PrimeTween` (scoped npm registry) to `Project/Packages/manifest.json`; confirm clean resolution in `packages-lock.json` on Unity `6000.7.0f1` (IL2CPP, no CoreCLR).
  - Create UPM packages: `Packages/com.puzzlekit.core` (`Runtime`, `Editor`, `Adapters/*`, `Tests`) and `Packages/com.puzzlekit.game-editor` (`Editor`), referenced via `file:` from `Project/Packages/manifest.json`.
  - Configure single lightweight mobile URP quality preset (HDR off, 60 FPS target) with both 2D Renderer and Universal 3D Renderer ready.
  - Implement initial **Setup & Dependency Validator** (`PuzzleKit.Core.Editor`) warning when `PrimeTween`, `UniTask`, or `VContainer` is missing from a game's `manifest.json`.
  - Ensure `.gitignore` keeps `Art/` and `Anim/` excluded from template git history.
- **Verification:** Unity compiles with zero errors/warnings; dependency validator detects missing/present packages; assembly graph confirms Core has zero refs to gameplay or adapters.

## Phase 1: Core Infrastructure, Messaging, Viewport/Board Fitter & Staged Boot
- **Goal:** Working Boot → Home → Gameplay scene lifecycle with VContainer, UniTask, reactive state, and 2D/3D responsive framing.
- **Deliverables:**
  - `ObservableProperty<T>` (zero-alloc, late-join safe) and VContainer-scoped `IMessageBus`.
  - `RootLifetimeScope` (`DontDestroyOnLoad`), `SceneNavigator`, Child Scope base (`HomeScope`, `GameplayScope`), and **Staged Async Boot** (`IBootTask` Stage 1 Local Critical → Stage 2 Parallel Network/SDK with timeout → Stage 3 Navigation).
  - Loading Screen UI with smooth progress bar & graceful offline/timeout handling.
  - Responsive Portrait `1080x2340` (`Expand`) kit: `SafeAreaFitter`, `ResponsiveWidthFitter` (tablet max-width centered), and `BoardViewportFitter` supporting both **Orthographic (2D)** and **Perspective (3D)** cameras.
- **Verification:** EditMode tests for `ObservableProperty`, `IMessageBus`, and Staged Boot ordering/timeout; PlayMode boot from Boot scene → Loading → Home across phone (19.5:9), narrow (21:9), and tablet (4:3) aspect ratios.

## Phase 2: UI Shell, PrimeTween Game Feel, Popup Queue & Localization
- **Goal:** Complete reskinnable Main Menu shell with out-of-the-box puzzle game feel and EN/VI localization.
- **Deliverables:**
  - Sub-Canvas partitioned uGUI architecture + `UIThemeConfig` ScriptableObject & Prefab Variant conventions.
  - 3-Tab Main Menu (`Home`, `Shop`, `Settings`) with spring tab transitions; Home screen with Play button + slots for Check-in, Event, and Special Deal popups.
  - Priority-ordered **Home Popup Queue** (configured via ScriptableObject, one popup at a time) + `AndroidBackHandler` (popup → Home exit confirm → gameplay pause).
  - Central **`UIGameFeelPreset`** (PrimeTween): button press squash/stretch/bounce, popup dim+elastic, tab spring, coin/reward fly-to-HUD + rolling counter punch, smooth progress fill, insufficient-funds shake (with per-component override).
  - Lightweight CSV/JSON `ILocalizationService` (EN + VI starter table, `< >` language switcher in Settings, TMP Font Fallback switching).
- **Verification:** EditMode tests for Popup Queue priority & Localization key resolution/fallback; PlayMode walkthrough of all 3 tabs, popups, Back navigation, language switch, and PrimeTween juice.

## Phase 3: Save System, Settings, Audio & Haptics
- **Goal:** Crash-safe persistence and complete Settings/Audio/Haptics pipeline.
- **Deliverables:**
  - `ISaveService` with atomic `.tmp` → flush → swap + `.bak` auto-recovery, `schemaVersion` + linear `ISaveMigration` chain, lightweight checksum/obfuscation, extensible `ISaveSection` registration.
  - Auto-save hooks for: level end (Win & Lose), transaction, reward claim, Settings change (debounced), and `OnApplicationPause`/`OnApplicationFocus`/Quit.
  - 3-group `AudioMixer` (`Master`, `Music`, `SFX`), `IAudioService` with independent toggle+slider persistence and automatic mute/pause on Ad display & app backgrounding.
  - `IHapticService` with mobile implementation + Settings toggle.
  - Wire Settings screen completely (Music, SFX, Haptics, Language).
- **Verification:** EditMode NUnit tests for atomic save, `.bak` corruption recovery, linear schema migration, and custom `ISaveSection`; PlayMode persistence test across play sessions.

## Phase 4: Level Loading, Live CDN Sync & 2D/3D Demo Gameplay Baseline
- **Goal:** Prove the Core ↔ Gameplay contract and serverless live level updates with two minimal, genuinely different demos (2D Ortho & 3D Perspective).
- **Deliverables:**
  - `ILevelSession`, `IRevivable`, `IBoosterHandler`, `IGameplayFactory`, `LevelFlowController` (Start, Pause, Win, Lose, Restart, Revive, Booster hooks).
  - JSON `LevelManifest` + `ILevelDataProvider` (built-in `StreamingAssets` snapshot + `RemoteLevelSyncService` fetching changed/new JSON from static CDN into atomic `persistentDataPath/LevelCache/` with silent offline fallback).
  - Configurable End-of-Levels modes (`LoopFromLevel`, `ShowComingSoon`).
  - **Demo2D** (URP 2D Renderer, Ortho camera, e.g. simple tile/color match or lights-out puzzle) and **Demo3D** (URP 3D Renderer, Perspective camera, e.g. 3D block/stack sort or rotation puzzle), each in its own assembly referencing Core only.
- **Verification:** EditMode tests for manifest diffing, cache fallback, corrupted remote rejection, and end-of-level looping; PlayMode smoke tests completing/failing/restarting levels in both Demo2D and Demo3D.

## Phase 5: Economy, Inventory, Authoritative Time, Rewards & Events/Deals
- **Goal:** Full monetization-ready economy loop with clock-tamper protection.
- **Deliverables:**
  - `IEconomyService` (`Coin` soft / `Gem` hard, customizable `CurrencyConfig`, configurable spend sinks, Shop `Gem → Coin` bundles) and string-ID `IInventoryService` (Boosters/Items).
  - `ITimeService`: HTTPS `Date`-header sync (static CDN + fallback HTTPS endpoints) + monotonic `realtimeSinceStartup` drift guard; offline state cleanly locks reward claims.
  - Decoupled **Daily Reward** & streak-based **Weekly Reward** (each independently toggleable in config; Weekly includes configurable **Streak Recovery / Catch-up** hook).
  - `IEventDealService`: ScriptableObject-configured Events & Special Deals supporting both fixed UTC calendar windows and personal unlock countdowns, wired to Home Banner/Popup Queue.
- **Verification:** EditMode NUnit tests for currency/inventory ops, anti-clock-tampering (forward/backward clock shift, offline lock), independent Daily/Weekly toggling, Weekly streak break & recovery, and Event/Deal timer expiry.

## Phase 6: Ads & Privacy Consent (LevelPlay Adapter)
- **Goal:** Complete Ads mediation & privacy pipeline behind Core interfaces with Editor Fakes.
- **Deliverables:**
  - `IAdService`, `FakeAdService` (Editor simulation: ready/not-ready, complete/closed-early), and `AdsManager` enforcing `AdsConfig` (Rewarded placements with caps/cooldowns; Interstitial `minLevel`, `firstAdDelay`, `cooldownBetweenInter`, `cooldownAfterRewarded`, configurable triggers; `RemoveAdsMode`: forced-only vs ad-free with reward caps).
  - `IConsentService` (iOS ATT + GDPR/UMP flow before Ads init + Settings Privacy Options button + COPPA flag).
  - Verify `com.unity.services.levelplay` current docs & install into `Project`; implement isolated `PuzzleKit.Adapters.LevelPlay` adapter assembly; hook Audio auto-mute on ad open/close.
- **Verification:** EditMode tests for all cooldowns, caps, `minLevel`, both `RemoveAdsMode` behaviors, and closed-early zero-reward guarantee; Editor PlayMode test with `FakeAdService` + compile check with LevelPlay adapter.

## Phase 7: In-App Purchases (Unity IAP v5 Adapter)
- **Goal:** Store-compliant IAP flow for Shop & Special Deals.
- **Deliverables:**
  - `IIapService`, `FakeIapService` (Editor purchase/fail/cancel/restore simulation), `IReceiptValidator` (local `CrossPlatformValidator` + server hook).
  - Wire Shop & Special Deal buy buttons (Consumables + Non-Consumable Remove Ads) and mandatory iOS **Restore Purchases** button; auto-save immediately on confirmed purchase.
  - Verify `com.unity.purchasing` v5 docs & install; implement isolated `PuzzleKit.Adapters.UnityIAP` adapter (`StoreController` API).
- **Verification:** EditMode tests for purchase grant idempotency, Remove Ads entitlement sync, and restore flow; PlayMode Shop & Special Deal end-to-end test via `FakeIapService`.

## Phase 8: Analytics Tracking, Remote Config & Crash Reporting
- **Goal:** Complete telemetry, hot-tunable remote balance, and crash reporting seam.
- **Deliverables:**
  - `IAnalyticsService` (multi-collector fan-out + Editor Console logger) wired to all 7 required metrics (`session_start`/`end`, `level_start`/`complete`/`fail`, `booster_used`, first/last login, `ad_interstitial_shown`, `ad_rewarded_shown` by placement).
  - `SessionTracker` enforcing configurable background timeout (**30s default**) so ad views / brief switches stay within the same session.
  - `IRemoteConfigService` reading `remote_config.json` from the same Static CDN (overriding prices, Ads cooldowns/triggers, Event/Deal flags/schedules with safe local fallback).
  - `ICrashReporter` seam + isolated `PuzzleKit.Adapters.Firebase` adapter assembly (compiled conditionally when Firebase SDK is present).
- **Verification:** EditMode tests for session timeout boundary (<30s vs >=30s), exact event payloads for all 7 metric groups, and Remote Config merge/fallback.

## Phase 9: Unified Game Editor, Debug Menu, Build Scripts & Zero-Core-Edit Acceptance
- **Goal:** Deliver designer-ready authoring tools, QA debug menu, build automation, and pass final acceptance criteria.
- **Deliverables:**
  - **`com.puzzlekit.game-editor` Unified Game Editor Window:**
    - Levels tab (list, reorder, duplicate, difficulty, schema validation, 1-click Playtest, bulk Export/Import JSON, 1-click CDN `ILevelPublisher`).
    - Shared Config tabs (Economy/Shop, Daily/Weekly Rewards, Events/Deals, Ads/Placements, Localization, Remote Config).
    - Pluggable extensions: `IGameLevelEditorModule` (implemented for both Demo2D & Demo3D), optional `ILevelSolver` async batch harness (with demo solver example), optional `IGameConfigTab`.
  - **Runtime Debug Overlay** (`#if PUZZLEKIT_DEBUG || DEVELOPMENT_BUILD`, stripped in Release): 3-finger/corner gesture, Jump/Win/Lose level, grant Coin/Gem/Boosters, wipe save, force Ads & reset cooldowns, Virtual Time Travel (day/hour offset), Analytics log viewer, FPS/Memory.
  - Complete **Setup & Config Validator**, **Android/iOS Build Scripts** (Dev/Release defines, auto build-number bump), and **`docs/NEW_GAME_CHECKLIST.md`**.
  - Full test run (EditMode + PlayMode smoke tests for Demo2D & Demo3D) and final **Zero-Core-Edit Audit** confirming Demo2D and Demo3D run identically against untouched `com.puzzlekit.core`.
- **Verification:** Designer workflow walkthrough (edit level + config → validate → solve → playtest → export/publish); Release build strip verification; Demo2D & Demo3D pass all checks with `diff(Core) == 0`.
