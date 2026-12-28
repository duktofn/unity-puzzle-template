# Firebase Adapter (`com.duktofn.puzzlekit-adapter-firebase`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-adapter-firebase.md)

Isolated Firebase SDK adapter providing `FirebaseBootstrap`, `FirebaseAnalyticsCollector` (`IAnalyticsCollector`), and `FirebaseCrashReporter` (`ICrashReporter`) for `com.duktofn.puzzlekit-core`.

- **Package ID:** `com.duktofn.puzzlekit-adapter-firebase`
- **Version:** `0.3.0` (`#com.duktofn.puzzlekit-adapter-firebase@0.3.0`)
- **Assembly / Namespace:** `PuzzleKit.Adapters.Firebase`

---

## Installation & SDK Constraints

### 1. Add UPM Package (`Packages/manifest.json`)

```json
{
  "dependencies": {
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#com.duktofn.puzzlekit-adapter-firebase@0.3.0"
  }
}
```

### 2. Install Official Firebase Unity SDK (`>= 12.0.0`, live-verified on `14.3.0`)

Download matching `.tgz` packages from the [Google Packages for Unity Archive](https://developers.google.com/unity/archive) or [Firebase Unity SDK Releases](https://github.com/firebase/firebase-unity-sdk/releases) and add them via **Window > Package Manager > + > Add package from tarball...** in order:

1. `com.google.external-dependency-manager` (skip if EDM4U is already installed via LevelPlay)
2. `com.google.firebase.app-14.3.0.tgz`
3. `com.google.firebase.analytics-14.3.0.tgz`
4. `com.google.firebase.crashlytics-14.3.0.tgz`

### 3. Assembly Compilation Rules (`PuzzleKit.Adapters.Firebase.asmdef`)

`defineConstraints` is intentionally empty (`[]`) so partial installs (e.g., Analytics without Crashlytics) still compile cleanly. Each source file is gated individually via per-module `versionDefines`:

| UPM Package (`expression: "12.0.0"`) | Auto-Defined Symbol | Compiled Type |
|---|---|---|
| `com.google.firebase.app` | `PUZZLEKIT_FIREBASE_APP` | `FirebaseBootstrap` |
| `com.google.firebase.analytics` | `PUZZLEKIT_FIREBASE_ANALYTICS` | `FirebaseAnalyticsCollector` |
| `com.google.firebase.crashlytics` | `PUZZLEKIT_FIREBASE_CRASHLYTICS` | `FirebaseCrashReporter` |

If you install Firebase via legacy `.unitypackage` instead of `.tgz` tarballs, add `PUZZLEKIT_FIREBASE` to **Player Settings > Scripting Define Symbols** (all three files accept `PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_<MODULE>`).

---

## `RootLifetimeScope` Wiring

Register `FirebaseBootstrap`, `FirebaseAnalyticsCollector`, `FirebaseCrashReporter`, and a Stage 2 `IBootTask` so Firebase initializes in parallel during boot and flushes buffered startup events/logs once `FirebaseBootstrap.Ready` fires.

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using VContainer;
#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_APP || PUZZLEKIT_FIREBASE_ANALYTICS || PUZZLEKIT_FIREBASE_CRASHLYTICS
using PuzzleKit.Adapters.Firebase;
#endif

public sealed class GameRootLifetimeScope : RootLifetimeScope
{
    protected override void ConfigureMonetizationServices(IContainerBuilder builder)
    {
        // Register IAdService, IConsentService, IIapService, IReceiptValidator here.

#if UNITY_EDITOR || PUZZLEKIT_DEBUG
        builder.Register<EditorConsoleAnalyticsCollector>(Lifetime.Singleton)
            .As<IAnalyticsCollector>();
#endif

#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_APP
        builder.Register<FirebaseBootstrap>(Lifetime.Singleton);
        builder.Register<FirebaseInitBootTask>(Lifetime.Singleton).As<IBootTask>();
#endif

#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_ANALYTICS
        builder.Register(resolver => new FirebaseAnalyticsCollector(
                resolver.Resolve<FirebaseBootstrap>()),
            Lifetime.Singleton)
            .As<IAnalyticsCollector>();
#endif
    }

    protected override void ConfigureGameServices(IContainerBuilder builder)
    {
#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_CRASHLYTICS
        builder.Register(resolver => new FirebaseCrashReporter(
                resolver.Resolve<FirebaseBootstrap>()),
            Lifetime.Singleton)
            .As<ICrashReporter>();
#endif
    }
}

#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_APP
public sealed class FirebaseInitBootTask : IBootTask
{
    private readonly FirebaseBootstrap _bootstrap;

    public FirebaseInitBootTask(FirebaseBootstrap bootstrap)
    {
        _bootstrap = bootstrap;
    }

    public BootStage Stage => BootStage.NetworkAndSdk;
    public int Order => 10;

    public async UniTask ExecuteAsync(CancellationToken ct)
    {
        await _bootstrap.InitializeAsync(ct);
    }
}
#endif
```

- `RootLifetimeScope.ConfigureCoreServices` injects every registered `IAnalyticsCollector` (`IReadOnlyList<IAnalyticsCollector>`) into `AnalyticsService`.
- Registering `FirebaseCrashReporter` in `ConfigureGameServices` overrides Core's default `NoOpCrashReporter`.

---

## Config Setup & Platform Checklist

1. **Firebase Config Files:** Download `google-services.json` (Android) and `GoogleService-Info.plist` (iOS) from Firebase Console and place them inside `Assets/` (never commit production keys to template packages).
2. **Bundle / Package ID Match:** Confirm `PlayerSettings.applicationIdentifier` matches the `package_name` in `google-services.json` and `BUNDLE_ID` in `GoogleService-Info.plist`.
3. **Android:** Run **Assets > External Dependency Manager > Android Resolver > Resolve** after adding `.tgz` packages; verify Crashlytics Gradle plugin uploads native/IL2CPP mapping files for Release `.aab` builds.
4. **iOS:** Verify EDM4U CocoaPods resolution generates the workspace (`Unity-iPhone.xcworkspace`) and Xcode runs the Crashlytics dSYM upload script in Release builds.

---

## Runtime Behavior, Release Safety & Troubleshooting

### Startup Buffering & Parameter Sanitization

- **`FirebaseBootstrap.InitializeAsync(ct)`** deduplicates concurrent calls, runs `FirebaseApp.CheckAndFixDependenciesAsync()`, switches back to Unity's main thread (`UniTask.SwitchToMainThread()`), accesses `FirebaseApp.DefaultInstance`, sets `IsReady = true`, and invokes `Ready`. Failures log a warning and return `false`; cancellations return `false` silently without blocking boot.
- **`FirebaseAnalyticsCollector`** buffers up to **32** events (FIFO, dropping oldest on overflow) until `FirebaseBootstrap.Ready` fires, then flushes automatically. Before calling `FirebaseAnalytics.LogEvent`, it enforces Firebase limits:
  - Event and parameter names clamped to **40** chars.
  - String values clamped to **100** chars.
  - Maximum **25** parameters per event.
  - Types mapped natively: `string`, `long`, `int`, `double`, `float` -> `double`, `bool` -> `1L`/`0L`, fallback `ToString()`.
- **`FirebaseCrashReporter`** buffers up to **32** entries (`RecordException`, `SetCustomKey`, `Log`) until `FirebaseBootstrap.Ready` fires, then flushes to `Firebase.Crashlytics.Crashlytics`.

### Release Build Safety

- `ReleaseMonetizationBuildGuard` enforces Ads/IAP adapters only; it does **not** fail if Firebase is unwired (Core falls back to `NoOpCrashReporter` and no collectors). Verify Firebase registrations in your `RootLifetimeScope` subclass and gate `EditorConsoleAnalyticsCollector` behind `#if UNITY_EDITOR || PUZZLEKIT_DEBUG`.

### Common Issues

| Symptom | Cause & Fix |
|---|---|
| `FirebaseBootstrap` / collector types missing | Installed Firebase `.tgz` version is `< 12.0.0`, or `.unitypackage` was used without defining `PUZZLEKIT_FIREBASE`. |
| Events stay buffered and never appear in DebugView | `FirebaseBootstrap.InitializeAsync(ct)` was never called (add `FirebaseInitBootTask`), or `CheckAndFixDependenciesAsync` returned non-`Available` (check Play Services on device/emulator). |
| Missing earliest startup events | More than 32 events/entries were queued before `FirebaseBootstrap.Ready` fired (FIFO cap is `32`). Keep `FirebaseInitBootTask` early in `BootStage.NetworkAndSdk`. |
| Android build fails with missing `google-services.json` | File is outside `Assets/` or `package_name` does not match `PlayerSettings.applicationIdentifier`. |

---

[Wiki Home](Home.md) | [Core Wiki](com.duktofn.puzzlekit-core.md)
