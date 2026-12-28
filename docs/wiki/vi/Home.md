# Wiki tài liệu PuzzleKit

[Read the English version](../Home.md)

Bộ nền tảng tái sử dụng để làm game puzzle mobile trên **Unity `6000.7.0f1`** (IL2CPP, màn hình dọc `1080x2340`, URP 2D & Universal 3D).

Nguyên tắc cốt lõi: **Zero-Core-Edit** — cài gói qua UPM, nối các service riêng của game trong lớp con `RootLifetimeScope`, và không bao giờ chỉnh sửa `Packages/com.duktofn.puzzlekit-core`.

---

## Bảng tổng hợp các gói

Tất cả gói hướng tới Unity `6000.7` (`6000.7.0f1`). URL gốc Git UPM: `https://github.com/duktofn/unity-puzzle-template.git`.

| Gói | Phiên bản & Git Tag | Hướng dẫn Wiki | Gói phụ thuộc / SDK bắt buộc | Vai trò |
|---|---|---|---|---|
| `com.duktofn.puzzlekit-core` | `0.3.0` (`#com.duktofn.puzzlekit-core@0.3.0`) | [Hướng dẫn Core](com.duktofn.puzzlekit-core.md) | `com.cysharp.unitask` (`2.5.12`), `jp.hadashikick.vcontainer` (`1.20.0`), `com.unity.inputsystem` (`6.7.0`), `com.unity.ugui` (`2.7.0`), `com.unity.nuget.newtonsoft-json` (`3.2.2`) | Khởi động (boot), lưu game, kinh tế, phần thưởng, sự kiện, level, âm thanh/rung, bản địa hóa, contract kiếm tiền/telemetry, bộ kiểm tra và build guard |
| `com.duktofn.puzzlekit-game-feel` | `0.3.1` (`#com.duktofn.puzzlekit-game-feel@0.3.1`) | [Hướng dẫn Game Feel](com.duktofn.puzzlekit-game-feel.md) | `com.duktofn.puzzlekit-core`, `com.kyrylokuzyk.primetween` (`1.5.3` qua `registry.npmjs.org`), `com.unity.ugui` | `UIGameFeelPreset`, `UIGameFeelPlayer` không trạng thái dùng PrimeTween, hiệu ứng pool `CurrencyFlyAnimation` & `CurrencyScatterAnimation` |
| `com.duktofn.puzzlekit-ui-layout` | `0.2.0` (`#com.duktofn.puzzlekit-ui-layout@0.2.0`) | [Hướng dẫn UI Layout](com.duktofn.puzzlekit-ui-layout.md) | `com.duktofn.puzzlekit-core`, `com.duktofn.puzzlekit-game-feel`, `com.kyrylokuzyk.primetween` (`1.5.3`), `com.unity.ugui` | Bộ màn hình dọc `1080x2340`, shell 3 tab, HUD, popup Login/Pause/Win/Lose và công cụ tạo prefab/scene 1-click |
| `com.duktofn.puzzlekit-game-editor` | `0.3.0` (`#com.duktofn.puzzlekit-game-editor@0.3.0`) | [Hướng dẫn Game Editor](com.duktofn.puzzlekit-game-editor.md) | `com.duktofn.puzzlekit-core` | Cửa sổ `Window > PuzzleKit > Game Editor` dạng module cho level, cấu hình, batch solver, chơi thử và xuất CDN |
| `com.duktofn.puzzlekit-adapter-levelplay` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-levelplay@0.3.0`) | [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) | `com.duktofn.puzzlekit-core`, `com.unity.services.levelplay` (`>= 9.5.0`) | `IAdService` + `IConsentService` qua LevelPlay SDK 9.5+ |
| `com.duktofn.puzzlekit-adapter-unityiap` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-unityiap@0.3.0`) | [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) | `com.duktofn.puzzlekit-core`, `com.unity.purchasing` (`>= 5.0.0`) | `IIapService` + `IReceiptValidator` qua Unity IAP v5 `StoreController` |
| `com.duktofn.puzzlekit-adapter-firebase` | `0.3.0` (`#com.duktofn.puzzlekit-adapter-firebase@0.3.0`) | [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md) | `com.duktofn.puzzlekit-core`, `com.google.firebase.{app,analytics,crashlytics}` (`>= 12.0.0`) | `FirebaseBootstrap`, `IAnalyticsCollector`, `ICrashReporter` |

---

## Kiến trúc & ranh giới Zero-Core-Edit

```mermaid
flowchart TD
    subgraph External["Gói ngoài & SDK bên thứ ba"]
        UT["UniTask 2.5.12"]
        VC["VContainer 1.20.0"]
        PT["PrimeTween 1.5.3"]
        LP_SDK["LevelPlay SDK >= 9.5.0"]
        IAP_SDK["Unity IAP >= 5.0.0"]
        FB_SDK["Firebase SDK >= 12.0.0"]
    end

    subgraph CoreBoundary["Ranh giới Zero-Core-Edit (Không tham chiếu Game hoặc SDK)"]
        CORE["com.duktofn.puzzlekit-core (0.3.0)"]
    end

    subgraph Optional["Module UI & công cụ tùy chọn"]
        GF["com.duktofn.puzzlekit-game-feel (0.3.1)"]
        UIL["com.duktofn.puzzlekit-ui-layout (0.2.0)"]
        ED["com.duktofn.puzzlekit-game-editor (0.3.0)"]
    end

    subgraph Adapters["Adapter SDK tách biệt"]
        ADP_LP["com.duktofn.puzzlekit-adapter-levelplay (0.3.0)"]
        ADP_IAP["com.duktofn.puzzlekit-adapter-unityiap (0.3.0)"]
        ADP_FB["com.duktofn.puzzlekit-adapter-firebase (0.3.0)"]
    end

    GAME["Assembly game (RootLifetimeScope + Gameplay)"]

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

`SetupDependencyValidator` (`Window > PuzzleKit > Setup & Dependency Validator`) kiểm soát danh sách cho phép của Core (`UniTask`, `VContainer`, `Unity.TextMeshPro`, `Unity.InputSystem`) ngay khi soạn thảo, còn `ReleaseMonetizationBuildGuard` đảm bảo có adapter Ads/IAP thật khi build Release.

---

## Cài đặt nhanh theo nhu cầu

Thêm khối tương ứng vào `Packages/manifest.json` trong dự án URP Unity `6000.7.0f1`. Cũng cần đảm bảo `com.unity.ugui` và `com.unity.inputsystem` đã được khai báo trực tiếp trong `dependencies` của `Packages/manifest.json` nếu template Unity ban đầu chưa có (được kiểm tra bởi `SetupDependencyValidator`).

### Tùy chọn A: Tối giản chỉ dùng Core (Làm prototype / Fake trong Editor)

Không cần `scopedRegistries`, PrimeTween hay SDK quảng cáo/IAP. Core tự dùng `FakeAdService`, `FakeConsentService`, `FakeIapService` và `EditorConsoleAnalyticsCollector` trong bản Editor/Dev.

```json
{
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0"
  }
}
```

### Tùy chọn B: Bộ đầy đủ (UI casual + Game Editor + Kiếm tiền)

Bao gồm `PrimeTween` (`scopedRegistries`), hiệu ứng & layout UI, Game Editor hợp nhất và cả 3 adapter SDK cho bản phát hành. Cài thêm SDK bên thứ ba tương ứng (LevelPlay, Unity IAP, Firebase) theo hướng dẫn ở từng trang adapter.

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

### Các bước tiếp theo

1. Chạy **Window > PuzzleKit > Setup & Dependency Validator** (`0 errors`).
2. Chạy **Tools > PuzzleKit > Apply Mobile URP Defaults** (tắt HDR, bật SRP Batcher, tắt vSync).
3. Làm theo [Checklist tạo game mới](../../NEW_GAME_CHECKLIST.md) để nối contract gameplay, config, adapter và build Release.
