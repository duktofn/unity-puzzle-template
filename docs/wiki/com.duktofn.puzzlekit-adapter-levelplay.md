# LevelPlay Adapter (`com.duktofn.puzzlekit-adapter-levelplay`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-adapter-levelplay.md)

Isolated LevelPlay SDK 9.5+ adapter implementing `IAdService` and `IConsentService` from `com.duktofn.puzzlekit-core`.

- **Package ID:** `com.duktofn.puzzlekit-adapter-levelplay`
- **Version:** `0.3.0` (`#com.duktofn.puzzlekit-adapter-levelplay@0.3.0`)
- **Assembly / Namespace:** `PuzzleKit.Adapters.LevelPlay`

---

## Installation & SDK Constraints

### 1. Add UPM Package (`Packages/manifest.json`)

```json
{
  "dependencies": {
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#com.duktofn.puzzlekit-adapter-levelplay@0.3.0"
  }
}
```

### 2. Install LevelPlay SDK

1. In **Window > Package Manager** (Unity Registry), install **Ads Mediation** (`com.unity.services.levelplay`, version `>= 9.5.0`; verified on `9.7.1`).
2. Install **External Dependency Manager for Unity (EDM4U)** (`com.unity.external-dependency-manager`) when adding third-party mediation network adapters (Android Gradle / iOS CocoaPods resolution).

### 3. Assembly Compilation Rules (`PuzzleKit.Adapters.LevelPlay.asmdef`)

| Setting | Value | Behavior |
|---|---|---|
| `references` | `PuzzleKit.Core.Runtime`, `UniTask`, `Unity.LevelPlay` | References Core contracts and LevelPlay SDK only |
| `defineConstraints` | `["PUZZLEKIT_LEVELPLAY"]` | Assembly is skipped until define is active |
| `versionDefines` | `com.unity.services.levelplay` `expression: "9.5.0"` -> `PUZZLEKIT_LEVELPLAY` | Auto-defined by UPM when LevelPlay `>= 9.5.0` is installed |

No manual scripting define is needed when installed via UPM.

---

## `RootLifetimeScope` Wiring

Subclass `RootLifetimeScope` in your Boot scene and override `ConfigureMonetizationServices(IContainerBuilder)`. Use factory lambdas because `LevelPlayConsentService` and `LevelPlayAdService` take optional parameters (VContainer does not use C# default parameter values during constructor injection).

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using UnityEngine;
using VContainer;
#if PUZZLEKIT_LEVELPLAY
using PuzzleKit.Adapters.LevelPlay;
#endif

public sealed class GameRootLifetimeScope : RootLifetimeScope
{
#if PUZZLEKIT_LEVELPLAY
    [SerializeField] private LevelPlayConfig _levelPlayConfig;
#endif

    protected override void ConfigureMonetizationServices(IContainerBuilder builder)
    {
#if PUZZLEKIT_LEVELPLAY
        builder.Register(resolver => new LevelPlayConsentService(
                resolver.Resolve<AdsConfig>(),
                consentFlow: RequestUmpConsentAsync,
                privacyOptionsFlow: ShowUmpPrivacyOptionsAsync,
                iosAttRequester: RequestIosAttAsync),
            Lifetime.Singleton)
            .As<IConsentService>();

        builder.Register(resolver => new LevelPlayAdService(
                _levelPlayConfig,
                resolver.Resolve<AdsConfig>(),
                resolver.Resolve<IAnalyticsService>()),
            Lifetime.Singleton)
            .As<IAdService>()
            .AsSelf();
#else
        builder.Register<FakeConsentService>(Lifetime.Singleton).As<IConsentService>();
        builder.Register<FakeAdService>(Lifetime.Singleton).As<IAdService>();
#endif

        // Also register IIapService, IReceiptValidator, and IAnalyticsCollector here.
    }

    private static UniTask<ConsentStatus> RequestUmpConsentAsync(CancellationToken ct)
    {
        // Hook your UMP / CMP consent SDK here and return Obtained, Denied, or NotRequired.
        return UniTask.FromResult(ConsentStatus.NotRequired);
    }

    private static UniTask<ConsentStatus> ShowUmpPrivacyOptionsAsync(CancellationToken ct)
    {
        // Re-open the CMP privacy options form from Settings.
        return UniTask.FromResult(ConsentStatus.Obtained);
    }

    private static UniTask<bool> RequestIosAttAsync(CancellationToken ct)
    {
        // Trigger iOS ATTrackingManager prompt on iOS devices; called only under UNITY_IOS && !UNITY_EDITOR.
        return UniTask.FromResult(true);
    }
}
```

### Initializing LevelPlay Strictly After Consent

`ConsentAndIapBootTask` (`BootStage.NetworkAndSdk`, `Order = 40`) runs `IConsentService.RequestConsentAsync(ct)`, which applies `SetCOPPA` / `SetGDPRConsent` and awaits iOS ATT. Because `BootRunner` runs Stage 2 tasks in parallel and `IAdService` has no `InitializeAsync` method, trigger `LevelPlayAdService.InitializeAsync(ct)` from a `DontDestroyOnLoad` owner (or a post-boot scene controller — **never** from a Boot-scene `MonoBehaviour`, which `BootRunner.RunAsync` unloads when transitioning to Home/Gameplay). Gate initialization on `consentService.Status != ConsentStatus.Unknown`, and subscribe to `BackgroundRetryRunner.OperationSucceeded` for `ConsentAndIapBootTask.RetryKey` when consent is still `Unknown`:

```csharp
// Run on a DontDestroyOnLoad owner (e.g. root lifecycle component) or post-boot scene.
await bootRunner.RunAsync(destroyCancellationToken);
#if PUZZLEKIT_LEVELPLAY
async UniTaskVoid InitLevelPlayAndBannerAsync(CancellationToken ct)
{
    await levelPlayAdService.InitializeAsync(ct);
    adsManager.RefreshBanner();
}

if (consentService.Status != ConsentStatus.Unknown)
{
    InitLevelPlayAndBannerAsync(destroyCancellationToken).Forget();
}
else
{
    void OnRetrySucceeded(string key)
    {
        if (key != ConsentAndIapBootTask.RetryKey || consentService.Status == ConsentStatus.Unknown)
        {
            return;
        }

        retryRunner.OperationSucceeded -= OnRetrySucceeded;
        InitLevelPlayAndBannerAsync(destroyCancellationToken).Forget();
    }

    retryRunner.OperationSucceeded += OnRetrySucceeded;
}
#endif
```

(Remember to unsubscribe `OnRetrySucceeded` on teardown/disposal if the retry never fires.) Do not call `IConsentService.RequestConsentAsync(ct)` a second time from another boot task — `LevelPlayConsentService` does not deduplicate `_consentFlow`.

---

## Config Setup & Platform Checklist

### 1. `LevelPlayConfig` Asset

Create via **Assets > Create > PuzzleKit > Config > LevelPlay Config** (`fileName: LevelPlayConfig`) and store outside `Packages/com.duktofn.puzzlekit-core`.

| Field | Purpose |
|---|---|
| `androidAppKey`, `iosAppKey` | Selected automatically via `ActiveAppKey` (`UNITY_IOS` vs Android) |
| `androidRewardedAdUnitId`, `iosRewardedAdUnitId` | Selected via `ActiveRewardedAdUnitId` |
| `androidInterstitialAdUnitId`, `iosInterstitialAdUnitId` | Selected via `ActiveInterstitialAdUnitId` |
| `androidBannerAdUnitId`, `iosBannerAdUnitId` | Selected via `ActiveBannerAdUnitId` (`BANNER`, `BottomCenter`, `RespectSafeArea = true`) |
| `enableBanner` | Must be `true` (alongside `AdsConfig.bannerEnabled`) for banner creation |
| `enableTestSuiteInDev` | Sets `is_test_suite = "enable"` before `Init` under `PUZZLEKIT_DEBUG \|\| DEBUG \|\| UNITY_EDITOR` |

### 2. Core `AdsConfig` Pairing

- `AdsConfig.childDirected`: Passed to `LevelPlayPrivacySettings.SetCOPPA(childDirected)`. When `true`, `LevelPlayConsentService` skips `_consentFlow` and applies `ConsentStatus.NotRequired`.
- `AdsConfig.bannerEnabled` & initial show: `LevelPlayAdService` creates the banner lazily only when visibility is requested, so call `AdsManager.RefreshBanner()` (or `IAdService.SetBannerVisible(true)`) after boot and `LevelPlayAdService.InitializeAsync` complete.
- `AdsConfig.removeAdsProductId` & `removeAdsMode`: Managed by `AdsManager`; purchasing Remove Ads publishes `EntitlementChangedMessage` and hides the banner automatically via `SetBannerVisible(false)`.
- Per-ad ILRD (`OnAdImpressionDataReady`) automatically forwards `ad_impression` (`ad_platform = "LevelPlay"`, `ad_source`, `ad_format`, `ad_unit_name`, `placement`, `currency = "USD"`, `value`) to `IAnalyticsService` on the main thread.

### 3. Android & iOS Platform Checklist

- **Android:** Set App Key & Ad Unit IDs in `LevelPlayConfig`, install mediation network adapters in LevelPlay Network Manager, run EDM4U Android Resolver, and add AdMob App ID if AdMob mediation is enabled.
- **iOS:** Set `NSUserTrackingUsageDescription` in `Info.plist`, include required SKAdNetwork IDs, wire `iosAttRequester` on `LevelPlayConsentService`, and bind your Settings privacy button to `IConsentService.RequiresPrivacyOptions` / `ShowPrivacyOptionsAsync(ct)`.

---

## Release Build Safety & Troubleshooting

### Release Build Guards

- `ReleaseMonetizationBuildGuard` (`IPreprocessBuildWithReport`, `IProcessSceneWithReport`) blocks non-Development builds if:
  - `PUZZLEKIT_ALLOW_FAKE_MONETIZATION` or `PUZZLEKIT_DEBUG` is defined.
  - No compiled non-Fake `IAdService` implementation exists in player assemblies.
  - Any `RootLifetimeScope` in enabled scenes fails to subclass `RootLifetimeScope` and override `ConfigureMonetizationServices`.
- `FakeAdService` and `FakeConsentService` throw `InvalidOperationException` if constructed in a Release build.

### Zero-Reward-on-Early-Close & Lifecycle Safety

- `LevelPlayAdService` tracks show generations (`_rewardedShowGeneration` vs `_rewardEarnedGeneration`). `ShowRewardedAsync` returns `AdResult.Completed` **only** if `OnAdRewarded` fired for that exact show before `OnAdClosed`; otherwise it returns `AdResult.ClosedEarly` and `AdsManager` grants no reward.
- Failed loads retry with capped exponential backoff (`2s` to `32s` via `DelayType.Realtime`), canceled cleanly in `Dispose()`.
- `Dispose()` unsubscribes all SDK callbacks, calls `DestroyAd()` on Rewarded, Interstitial, and Banner instances, and completes pending show tasks with `AdResult.Canceled`.

### Common Issues

| Symptom | Cause & Fix |
|---|---|
| `LevelPlayAdService` type not found | `com.unity.services.levelplay` is missing or `< 9.5.0`, so `PUZZLEKIT_LEVELPLAY` is not defined. Upgrade to `>= 9.5.0`. |
| Banner never appears | Verify both `LevelPlayConfig.enableBanner` and `AdsConfig.bannerEnabled` are `true`, `ActiveBannerAdUnitId` is set, `AdsManager.HasRemoveAds()` is `false`, and `AdsManager.RefreshBanner()` (or `IAdService.SetBannerVisible(true)`) is called after boot/LevelPlay initialization. |
| Settings Privacy Options button stays hidden | `LevelPlayConsentService.RequiresPrivacyOptions` is `true` only when `privacyOptionsFlow != null` was passed to its constructor. |
| Consent stays `ConsentStatus.Unknown` | `consentFlow` was `null` or returned `Unknown`; `ConsentAndIapBootTask` schedules background retry under key `"iap_init"`. |

---

[Wiki Home](Home.md) | [Core Wiki](com.duktofn.puzzlekit-core.md)
