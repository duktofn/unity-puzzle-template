# PuzzleKit Documentation Wiki

[Đọc bản tiếng Việt](vi/Home.md)

Reusable mobile puzzle foundation for **Unity `6000.7.0f1`** (IL2CPP, Portrait `1080x2340`, 2D & Universal 3D URP).

Core rule: **Zero-Core-Edit** — install packages via UPM, wire game-specific services in a `RootLifetimeScope` subclass, and never modify `Packages/com.duktofn.puzzlekit-core`.

---

## Package Matrix

All packages target Unity `6000.7` (`6000.7.0f1`). Git UPM base URL: `https://github.com/duktofn/unity-puzzle-template.git`.

| Package | Version & Git Tag | Wiki Guide | Required Peers / SDKs | Role |
|---|---|---|---|---|
| `com.duktofn.puzzlekit-core` | `0.3.0` (`#com.duktofn.puzzlekit-core@0.3.0`) | [Core Guide](com.duktofn.puzzlekit-core.md) | `com.cysharp.unitask` (`2.5.12`), `jp.hadashikick.vcontainer` (`1.20.0`), `com.unity.inputsystem` (`6.7.0`), `com.unity.ugui` (`2.7.0`), `com.unity.nuget.newtonsoft-json` (`3.2.2`) | Boot, save, economy, rewards, events, levels, audio/haptics, localization, monetization/telemetry contracts, validators & build guards |
| `com.duktofn.puzzlekit-game-feel` | `0.3.1` (`#com.duktofn.puzzlekit-game-feel@0.3.1`) | [Game Feel Guide](com.duktofn.puzzlekit-game-feel.md) | `com.duktofn.puzzlekit-core`, `com.kyrylokuzyk.primetween` (`1.5.3` via `registry.npmjs.org`), `com.unity.ugui` | `UIGameFeelPreset`, stateless PrimeTween `UIGameFeelPlayer`, pooled `CurrencyFlyAnimation` & `CurrencyScatterAnimation` |
| `com.duktofn.puzzlekit-ui-layout` | `0.2.0` (`#com.duktofn.puzzlekit-ui-layout@0.2.0`) | [UI Layout Guide](com.duktofn.puzzlekit-ui-layout.md) | `com.duktofn.puzzlekit-core`, `com.duktofn.puzzlekit-game-feel`, `com.kyrylokuzyk.primetween` (`1.5.3`), `com.unity.ugui` | Portrait `1080x2340` screens, 3-tab shell, HUD, Login/Pause/Win/Lose popups, and 1-click prefab/scene builder |
| `com.duktofn.puzzlekit-game-editor` | `0.3.0` (`#com.duktofn.puzzlekit-game-editor@0.3.0`) | [Game Editor Guide](com.duktofn.puzzlekit-game-editor.md) | `com.duktofn.puzzlekit-core` | Modular `Window > PuzzleKit > Game Editor` for levels, configs, batch solver, playtest, and CDN publishing |
| `com.duktofn.puzzlekit-adapter-levelplay` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-levelplay@0.3.0`) | [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) | `com.duktofn.puzzlekit-core`, `com.unity.services.levelplay` (`>= 9.5.0`) | `IAdService` + `IConsentService` via LevelPlay SDK 9.5+ |
| `com.duktofn.puzzlekit-adapter-unityiap` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-unityiap@0.3.0`) | [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) | `com.duktofn.puzzlekit-core`, `com.unity.purchasing` (`>= 5.0.0`) | `IIapService` + `IReceiptValidator` via Unity IAP v5 `StoreController` |
| `com.duktofn.puzzlekit-adapter-firebase` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-firebase@0.3.0`) | [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md) | `com.duktofn.puzzlekit-core`, `com.google.firebase.{app,analytics,crashlytics}` (`>= 12.0.0`) | `FirebaseBootstrap`, `IAnalyticsCollector`, `ICrashReporter` |

---

## Architecture & Zero-Core-Edit Boundaries

```mermaid
flowchart TD
    subgraph External["External Peers & Third-Party SDKs"]
        UT["UniTask 2.5.12"]
        VC["VContainer 1.20.0"]
        PT["PrimeTween 1.5.3"]
        LP_SDK["LevelPlay SDK >= 9.5.0"]
        IAP_SDK["Unity IAP >= 5.0.0"]
        FB_SDK["Firebase SDK >= 12.0.0"]
    end

    subgraph CoreBoundary["Zero-Core-Edit Boundary (No Game or SDK Refs)"]
        CORE["com.duktofn.puzzlekit-core (0.3.0)"]
    end

    subgraph Optional["Optional UI & Tooling Modules"]
        GF["com.duktofn.puzzlekit-game-feel (0.3.1)"]
        UIL["com.duktofn.puzzlekit-ui-layout (0.2.0)"]
        ED["com.duktofn.puzzlekit-game-editor (0.3.0)"]
    end

    subgraph Adapters["Isolated SDK Adapters"]
        ADP_LP["com.duktofn.puzzlekit-adapter-levelplay (0.3.0)"]
        ADP_IAP["com.duktofn.puzzlekit-adapter-unityiap (0.3.0)"]
        ADP_FB["com.duktofn.puzzlekit-adapter-firebase (0.3.0)"]
    end

    GAME["Game Assembly (RootLifetimeScope + Gameplay)"]

    CORE --> UT
    CORE --> VC

    GF --> CORE
    GF --> PT
    UIL --> GF
    UIL --> CORE
    ED --> CORE

    ADP_LP --> CORE
    ADP_LP --> LP_SDK
    ADP_IAP --> CORE
    ADP_IAP --> IAP_SDK
    ADP_FB --> CORE
    ADP_FB --> FB_SDK

    GAME --> CORE
    GAME -.-> UIL
    GAME -.-> ED
    GAME -.-> ADP_LP
    GAME -.-> ADP_IAP
    GAME -.-> ADP_FB
```

`SetupDependencyValidator` (`Window > PuzzleKit > Setup & Dependency Validator`) enforces the Core allowlist (`UniTask`, `VContainer`, `Unity.TextMeshPro`, `Unity.InputSystem`) at edit time, and `ReleaseMonetizationBuildGuard` enforces real Ads/IAP adapters at Release build time.

---

## Quickstart Installation Matrix

Add the chosen block to `Packages/manifest.json` in a Unity `6000.7.0f1` URP project. Also ensure `com.unity.ugui` and `com.unity.inputsystem` are listed directly under `dependencies` in `Packages/manifest.json` if your Unity project template did not include them (verified by `SetupDependencyValidator`).

### Option A: Minimal Core-Only (Prototyping / Editor Fakes)

No `scopedRegistries`, PrimeTween, or ad/IAP SDKs required. Core runs with `FakeAdService`, `FakeConsentService`, `FakeIapService`, and `EditorConsoleAnalyticsCollector` in Editor/Dev builds.

```json
{
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0"
  }
}
```

### Option B: Full Casual UI + Game Editor + Monetization Stack

Includes `PrimeTween` (`scopedRegistries`), UI Feel & Layouts, Unified Game Editor, and all 3 production SDK adapters. Install the matching third-party SDKs (LevelPlay, Unity IAP, Firebase) per each adapter guide.

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM / npmjs (PrimeTween)",
      "url": "https://registry.npmjs.org",
      "scopes": [
        "com.kyrylokuzyk"
      ]
    }
  ],
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.kyrylokuzyk.primetween": "1.5.3",

    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#com.duktofn.puzzlekit-game-feel@0.3.1",
    "com.duktofn.puzzlekit-ui-layout": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-ui-layout#com.duktofn.puzzlekit-ui-layout@0.2.0",
    "com.duktofn.puzzlekit-game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-editor#com.duktofn.puzzlekit-game-editor@0.3.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#com.duktofn.puzzlekit-adapter-levelplay@0.3.0",
    "com.duktofn.puzzlekit-adapter-unityiap": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-unityiap#com.duktofn.puzzlekit-adapter-unityiap@0.3.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#com.duktofn.puzzlekit-adapter-firebase@0.3.0"
  }
}
```

### Next Steps

1. Run **Window > PuzzleKit > Setup & Dependency Validator** (`0 errors`).
2. Run **Tools > PuzzleKit > Apply Mobile URP Defaults** (HDR off, SRP Batcher on, vSync off).
3. Follow the full [New Game Checklist](../NEW_GAME_CHECKLIST.md) to wire gameplay contracts, configs, adapters, and Release builds.
