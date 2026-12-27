# Unity Puzzle Game Template Specification (`PuzzleKit`)

## 1. Purpose & Non-Negotiable Principles

- **Goal:** A reusable Unity 6.7 LTS (`6000.7.0f1`) mobile puzzle game template (iOS & Android, Portrait `1080x2340`, URP 2D & 3D).
- **Zero-Core-Edit Rule:** Starting a new game only adds gameplay code, configures data/configs, and replaces art/audio/text. Zero edits to `com.puzzlekit.core`.
    - `PuzzleKit.Core.Runtime` never references any gameplay assembly or concrete third-party SDK assembly.
    - All third-party SDKs sit behind Core interfaces with Editor Fake implementations and live in isolated adapter `.asmdef` assemblies.
    - **Acceptance Gate:** Two distinct demo games (2D Ortho & 3D Perspective) run on the exact same `com.puzzlekit.core` with zero diff in Core.

## 2. Scope

### In Scope (v1)

- **Platform & Rendering:** Unity 6.7 LTS, C#, IL2CPP (no CoreCLR), iOS/Android, single lightweight mobile URP quality preset (HDR off, 60 FPS default) shipping both 2D Renderer and Universal 3D Renderer. Portrait `1080x2340` (`Expand` Canvas Scaler), full-bleed background, Safe Area UI, tablet max-width centered content (`ResponsiveWidthFitter`), camera board auto-fitter (Orthographic & Perspective).
- **DI & Async:** VContainer (`RootLifetimeScope` + scene Child Scopes `HomeScope`/`GameplayScope`), UniTask (Staged Async Boot, cancellation-safe), and optional PrimeTween (UI game feel in `com.duktofn.puzzlekit-game-feel`).
- **Boot Order:** Stage 1 (sequential, local): Config → Save → Audio/Settings → Localization → UI Root. Stage 2 (parallel, short timeout): Server Time, Level Sync, Remote Config, Ads, IAP, Analytics. Stage 3: Home, or straight to Level 1 for first-time users (configurable).
- **Offline & Failure Policy:** Gameplay, save and local/cached levels work fully offline. Daily/Weekly, IAP, Ads and Level Sync disable gracefully with a concise message, retry in the background (bounded), and re-enable automatically on success.
- **Communication:** Hybrid — DI Interfaces for commands/queries, Scoped C# Events + `ObservableProperty<T>` for UI/state, lightweight VContainer-scoped Message Bus for cross-cutting signals.
- **UI & Feel:** uGUI + TMP (Sub-Canvas partitioned), Loading Screen, 3-tab Main Menu (`Home`, `Shop`, `Settings`), priority-ordered Home Popup Queue, Android Back navigation, `UIThemeConfig` + Prefab Variant reskinning; optional `com.duktofn.puzzlekit-game-feel` package provides central `UIGameFeelPreset` / `UIGameFeelPlayer` (button squash/bounce, popup dim/elastic, tab spring, counter roll, progress fill, error shake) and pooled `CurrencyFlyAnimation` / `CurrencyScatterAnimation`.
- **Settings, Audio, Haptics & Localization:** Settings (Music toggle+slider, SFX toggle+slider, Haptics toggle, Language `< >` switcher, GDPR Privacy Options when applicable); 3-group `AudioMixer` (`Master`/`Music`/`SFX`) auto-muting during Ads and backgrounding; lightweight CSV/JSON `ILocalizationService` (EN + VI starter, TMP Font Fallback).
- **Level System & Live Updates:** Minimal `ILevelSession` + optional capabilities (`IRevivable`, `IBoosterHandler`), JSON levels + `levels_manifest.json` (bulk Export/Import), serverless Static CDN live updates with atomic local cache (`persistentDataPath`) & built-in fallback, configurable end-of-levels behavior (loop after tutorial cutoff or Coming Soon).
- **Economy, Inventory & Rewards:** Dual currencies (`Coin` soft / `Gem` hard, customizable via config, `Gem → Coin` Shop bundles), configurable spend sinks, string-ID Inventory/Boosters, decoupled Daily Reward & streak-based Weekly Reward (each independently toggleable, Weekly includes Streak Recovery hook), HTTPS `Date`-header authoritative time + monotonic uptime anti-clock-tampering (offline locks claim).
- **Events & Special Deals:** ScriptableObject-driven (Remote JSON overridable), supporting fixed UTC calendar windows and personal unlock countdowns, reusable Banner/Popup/Timer UI.
- **Ads & Consent:** LevelPlay (`com.unity.services.levelplay`, Unity Ads default network) behind `IAdService`, Interstitial + Rewarded (+ optional Banner hook off by default), configurable `RemoveAdsMode` (forced ads only OR ad-free rewarded with daily caps), placement caps/cooldowns/triggers (interstitial also `minLevel`, `firstAdDelay`), iOS ATT + GDPR/UMP via `IConsentService`, General Audience default (COPPA flag supported).
- **IAP:** Unity IAP v5 (`com.unity.purchasing`, `StoreController`) behind `IIapService`, Consumables + Non-Consumable Remove Ads, iOS Restore Purchases, `CrossPlatformValidator` local receipt validation for Google Play and StoreKit 1 only (StoreKit 2 validates on device) + server validation hook.
- **Purchase Safety:** Grant → await save (incl. transaction ID) → confirm purchase. Already-processed transaction IDs are never granted again.
- **Save System:** Atomic JSON (`.tmp` + `.bak` auto-recovery), `schemaVersion` + linear migration, lightweight checksum/obfuscation, extensible per-game `ISaveSection`; auto-saves on level Win & Lose, IAP/spend, reward claim, Settings change (debounced), and app background/quit.
- **Analytics, Remote Config & Crash:** `IAnalyticsService` (Firebase Analytics default adapter + Editor Console/Fake), multi-collector fan-out, `snake_case` events covering all required metric groups (sessions, level attempts/duration/fails, boosters, first/last login, interstitial and rewarded per session and placement, plus purchases and currency flow), 30s background session timeout; JSON `IRemoteConfigService` hosted on same Static CDN (overrides soft/hard-currency prices only (IAP prices come from the store), Ads cooldowns/triggers, Events/Deals); publishable from the Game Editor; isolated `ICrashReporter` seam.
- **Tools:** Unified Game Editor (`com.puzzlekit.game-editor`: Levels + Config tabs, Export/Import, 1-click CDN Publish, `IGameLevelEditorModule`, optional `ILevelSolver` async batch harness, optional `IGameConfigTab`), Runtime Debug Overlay (stripped in Release), Setup/Dependency Validator, Android/iOS Build Scripts, EditMode & PlayMode tests, `NEW_GAME_CHECKLIST.md`.
    - Game Editor writes only to the game's `Assets/`, never into a package; includes 1-click Playtest of the current level and Remote Config publish.
    - Debug Overlay (3-finger tap / hold top corner): jump to level, instant win/lose, edit currencies/boosters, wipe save, force ads and reset cooldowns, virtual time travel, analytics log viewer, FPS/memory.
    - Build Scripts: Android `.aab`/`.apk` and iOS Xcode project, Dev/Release defines, automatic `versionCode`/`buildNumber` bump. Release builds **fail** if any Fake Ads/IAP service would be wired.

### Deferred ("Để sau")

- Account Authentication (Apple Sign-In / Google Play Games) — `IAuthService` empty seam reserved.
- Cloud Save synchronization — `ICloudSaveProvider` seam reserved.
- IAP Subscriptions (VIP passes) & backend receipt verification server — hook reserved.
- Addressables remote art bundles — `ILevelDataProvider` abstraction allows plugging in later.
- Leaderboards, Achievements, Social/Multiplayer.

## 3. Repository & Package Layout

```text
d:\Projects\UnityTemplate\
├── Art/                                   # External art storage (excluded from template/git)
├── Anim/                                  # External anim storage (excluded from template/git)
├── docs/
│   ├── decisions/                         # Interview decision logs (A..H)
│   ├── TEMPLATE_SPEC.md
│   ├── IMPLEMENTATION_PLAN.md
│   └── NEW_GAME_CHECKLIST.md              # Created in Phase 9
├── codebase.md                            # Maintained after each phase
├── Packages/
│   ├── com.duktofn.puzzlekit-core/              # Core UPM package (zero edits per game)
│   │   ├── package.json
│   │   ├── Runtime/                             # PuzzleKit.Core.Runtime.asmdef
│   │   ├── Editor/                              # PuzzleKit.Core.Editor.asmdef (validators, build scripts)
│   │   └── Tests/                               # EditMode & PlayMode test assemblies
│   ├── com.duktofn.puzzlekit-game-feel/         # Optional UI game-feel & currency FX UPM package
│   │   ├── package.json
│   │   ├── Runtime/                             # PuzzleKit.GameFeel.Runtime.asmdef (PrimeTween + uGUI)
│   │   └── Tests/                               # PlayMode test assembly
│   ├── com.duktofn.puzzlekit-adapter-levelplay/ # PuzzleKit.Adapters.LevelPlay.asmdef
│   ├── com.duktofn.puzzlekit-adapter-unityiap/  # PuzzleKit.Adapters.UnityIAP.asmdef
│   ├── com.duktofn.puzzlekit-adapter-firebase/  # PuzzleKit.Adapters.Firebase.asmdef
│   └── com.duktofn.puzzlekit-game-editor/       # Unified Game Editor UPM package
│       ├── package.json
│       └── Editor/                              # PuzzleKit.GameEditor.Editor.asmdef
└── Project/                               # Unity 6000.7.0f1 Starter + 2D & 3D Demos
    ├── Packages/manifest.json             # References local packages via file: + external deps
    └── Assets/
        ├── Starter/                       # Default configs, themes, scenes, localization CSV
        ├── Demo2D/                        # 2D Ortho puzzle demo (isolated asmdef)
        └── Demo3D/                        # 3D Perspective puzzle demo (isolated asmdef)
```

### External UPM Dependencies (Declared in Game `manifest.json`, Verified by Editor Validator)

|Dependency|Package ID|Distribution|
|---|---|---|
|UniTask (Core)|`com.cysharp.unitask`|Git URL (`https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#<tag>`)|
|VContainer (Core)|`jp.hadashikick.vcontainer`|Git URL (`https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#<tag>`)|
|PrimeTween (`com.duktofn.puzzlekit-game-feel`)|`com.kyrylokuzyk.primetween`|Scoped npm registry (`https://registry.npmjs.org`, scope `com.kyrylokuzyk`)|
|LevelPlay (optional adapter)|`com.unity.services.levelplay`|Unity Registry (v9.7+/9.8+)|
|Unity IAP (optional adapter)|`com.unity.purchasing`|Unity Registry (v5.5+/5.6+)|

## 4. Module Dependency Architecture

```mermaid
flowchart TD
    subgraph GameProject["Game Project (Per-Game Code & Assets)"]
        Demo2D["Demo2D / Game2D Assembly"]
        Demo3D["Demo3D / Game3D Assembly"]
        Configs["Game Configs (SO / JSON / CSV)"]
    end

    subgraph EditorPkg["UPM: com.duktofn.puzzlekit-game-editor"]
        GameEditor["Unified Game Editor Window"]
        SolverHarness["Async ILevelSolver Harness"]
        Publisher["CDN ILevelPublisher"]
    end

    subgraph GameFeelPkg["UPM: com.duktofn.puzzlekit-game-feel (Optional)"]
        GameFeelRuntime["PuzzleKit.GameFeel.Runtime\n(UIGameFeelPreset, UIGameFeelPlayer,\nCurrencyFlyAnimation, CurrencyScatterAnimation)"]
    end

    subgraph CorePkg["UPM: com.duktofn.puzzlekit-core"]
        CoreRuntime["PuzzleKit.Core.Runtime\n(Boot, UI, Save, Audio, Loc, Level,\nEconomy, Rewards, Events, Ads/IAP/Analytics Contracts)"]
        CoreEditor["PuzzleKit.Core.Editor\n(Dependency Validator, Build Scripts)"]
    end

    subgraph Adapters["Isolated SDK Adapters (.asmdef)"]
        AdLevelPlay["PuzzleKit.Adapters.LevelPlay"]
        AdIAP["PuzzleKit.Adapters.UnityIAP"]
        AdFirebase["PuzzleKit.Adapters.Firebase"]
    end

    Demo2D --> CoreRuntime
    Demo3D --> CoreRuntime
    Demo2D --> Configs
    Demo3D --> Configs
    GameFeelRuntime --> CoreRuntime
    GameEditor --> CoreRuntime
    GameEditor --> CoreEditor
    AdLevelPlay --> CoreRuntime
    AdIAP --> CoreRuntime
    AdFirebase --> CoreRuntime
```

**Strict Dependency Rules:**

- `CoreRuntime` NEVER references `Demo2D`, `Demo3D`, `GameFeelRuntime`, `Adapters/*`, or `GameEditor`.
- `GameFeelRuntime` depends on `CoreRuntime` (`IAudioService`), `PrimeTween.Runtime`, `UniTask`, and `UnityEngine.UI` so games that do not need PrimeTween UI animations can stay Core-only.
- `Adapters/*` implement Core interfaces and are wired in the game's `RootLifetimeScope` installer (falling back to Fake implementations in Editor or when an SDK is absent; never Fake Ads/IAP in Release).
- Each adapter is its own package, so SDK upgrades cause no Core diff. Its `.asmdef` uses `versionDefines` + `defineConstraints` so the project compiles without the SDK (use a scripting define for SDKs not installed via UPM).

## 5. Key Core Contracts & Interfaces

### Gameplay & Level Boundary

```csharp
public interface ILevelSession : IAsyncDisposable
{
    event Action<LevelOutcome> Completed; // Win / Lose + stats (moves, duration, boostersUsed)
    UniTask LoadAsync(LevelContext context, CancellationToken ct);
    void StartLevel();
    void Pause();
    void Resume();
    UniTask RestartAsync(CancellationToken ct);
}

// Optional gameplay capabilities (implement only what the game uses)
public interface IRevivable { bool CanRevive { get; } UniTask<bool> TryReviveAsync(ReviveContext ctx, CancellationToken ct); }
public interface IBoosterHandler { bool CanUseBooster(string boosterId); UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct); }
public interface IGameplayFactory { UniTask<ILevelSession> CreateSessionAsync(LevelDescriptor desc, CancellationToken ct); }

public interface ILevelDataProvider
{
    UniTask<LevelManifest> GetManifestAsync(CancellationToken ct);
    UniTask<string> LoadLevelJsonAsync(string levelId, CancellationToken ct);
}
```

**Revive flow:** On `Completed(Lose)`, the session stays alive while Core offers a revive. A successful `TryReviveAsync` resumes the same attempt (`Completed` may fire again). `level_fail`, fail count and Lose auto-save are committed only once revive is declined, unavailable or failed.

### Reactive State & Cross-Cutting Bus

```csharp
public interface IReadOnlyObservableProperty<T>
{
    T Value { get; }
    IDisposable Subscribe(Action<T> listener, bool notifyImmediately = true);
}

public interface IMessageBus
{
    void Publish<T>(in T message) where T : struct;
    IDisposable Subscribe<T>(Action<T> handler) where T : struct;
}
```

### Boot, Save, Time & Settings

```csharp
public interface IBootTask { BootStage Stage { get; } int Order { get; } UniTask ExecuteAsync(CancellationToken ct); }
public interface ISaveSection { string SectionKey { get; } string SerializeJson(); void DeserializeJson(string json); void ResetToDefault(); }
public interface ISaveService { UniTask LoadAsync(CancellationToken ct); UniTask SaveAsync(SaveReason reason, CancellationToken ct); void RegisterSection(ISaveSection section); void WipeAll(); }
public interface ITimeService { bool IsTimeVerified { get; } DateTime UtcNow { get; } UniTask<bool> SyncAsync(CancellationToken ct); }
public interface IAudioService { /* Master/Music/SFX volume + mute + Ad/Pause suspension */ }
public interface IHapticService { bool Enabled { get; set; } void Play(HapticType type); }
public interface ILocalizationService { string CurrentLocale { get; } IReadOnlyList<string> SupportedLocales { get; } string Get(string key); void SetLocale(string localeCode); event Action LocaleChanged; }
```

### Economy, Rewards, Events, Ads, IAP & Telemetry

```csharp
public interface IEconomyService { long GetBalance(string currencyId); bool CanAfford(Cost cost); bool TrySpend(Cost cost, string source); void Grant(string currencyId, long amount, string source); IReadOnlyObservableProperty<long> ObserveBalance(string currencyId); }
public interface IInventoryService { int GetCount(string itemId); void Add(string itemId, int amount, string source); bool TryConsume(string itemId, int amount, string source); IReadOnlyObservableProperty<int> ObserveCount(string itemId); }
public interface IRewardService { /* Independent Daily & Weekly Streak + Streak Recovery hook */ }
public interface IEventDealService { /* Active UTC & personal-countdown Events/Deals */ }
public interface IAdService { bool IsRewardedReady(string placementId); bool IsInterstitialReady(); UniTask<AdResult> ShowRewardedAsync(string placementId, CancellationToken ct); UniTask<AdResult> ShowInterstitialAsync(string trigger, CancellationToken ct); void SetBannerVisible(bool visible); }
public interface IConsentService { bool RequiresPrivacyOptions { get; } UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct); UniTask ShowPrivacyOptionsAsync(CancellationToken ct); }
public interface IIapService { bool IsInitialized { get; } ProductInfo GetProduct(string productId); UniTask<PurchaseResult> PurchaseAsync(string productId, CancellationToken ct); UniTask<RestoreResult> RestorePurchasesAsync(CancellationToken ct); }
public interface IAnalyticsService { void Track(string eventName, IReadOnlyDictionary<string, object> parameters = null); }
public interface IRemoteConfigService { UniTask<bool> FetchAsync(CancellationToken ct); bool TryGetOverride<T>(string key, out T value); }
```

### Reserved Future Seams (Empty / No-Op Default in v1)

- `IAuthService`, `ICloudSaveProvider`, `ICrashReporter`, `IReceiptValidator` (local `CrossPlatformValidator` default for Google Play / StoreKit 1 + server hook).

### Game Editor Extension Points (`com.puzzlekit.game-editor`)

```csharp
public interface IGameLevelEditorModule { string DisplayName { get; } void OnDrawLevelInspector(LevelDocument doc); string CreateDefaultPayloadJson(); bool ValidatePayload(string json, out string error); }
public interface ILevelSolver { string SolverName { get; } UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct); }
public interface IGameConfigTab { string TabName { get; } int Order { get; } void OnGUI(); }
public interface ILevelPublisher { string DisplayName { get; } UniTask<PublishResult> PublishAsync(PublishBundle bundle, CancellationToken ct); }
```

## 6. Key Data Schemas (Summary)

- **Save File (`save.json` / `.tmp` / `.bak`):** `{ schemaVersion, checksum, updatedUtc, firstLoginUtc, lastLoginUtc, currentLevelIndex, levelStats{}, currencies{}, inventory{}, dailyState, weeklyState, activeDeals{}, settings, adState, entitlements{}, processedTransactionIds[], customSections{} }`.
- **Level Manifest (`levels_manifest.json`):** `{ schemaVersion, minClientVersion, contentVersion, updatedUtc, endOfLevelsMode, loopFromIndex, levels: [{ id, index, difficulty, hash, file }] }`.
    - A client older than `minClientVersion` ignores the remote manifest and keeps its cached/built-in levels.
- **Server Time:** Request `Date` with no-cache; if served from cache, add `Age`.
- **Remote Config (`remote_config.json`):** `{ schemaVersion, configVersion, priceOverrides{}, adsOverrides{}, eventOverrides{} }`.
- **Analytics Events (`snake_case`):**
    - `session_start` (`first_login_utc`, `last_login_utc`, `days_since_install`)
    - `session_end` (`duration_sec`, `inter_count`, `rewarded_count`)
    - `level_start` (`level_id`, `level_index`, `attempt_number`)
    - `level_complete` (`level_id`, `level_index`, `duration_sec`, `fail_count_prior`, `boosters_json`)
    - `level_fail` (`level_id`, `level_index`, `duration_sec`, `fail_count_total`, `boosters_json`)
    - `booster_used` (`level_id`, `booster_id`, `count_in_attempt`)
    - `ad_interstitial_shown` (`trigger`, `session_inter_count`)
    - `ad_rewarded_shown` (`placement`, `completed`, `session_rewarded_count`)
    - `iap_purchase` (`product_id`, `transaction_id`)
    - `currency_earned` (`currency_id`, `amount`, `source`)
    - `currency_spent` (`currency_id`, `amount`, `source`)