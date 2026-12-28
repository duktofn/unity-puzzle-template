# Adapter Firebase (`com.duktofn.puzzlekit-adapter-firebase`)

[Read the English version](../com.duktofn.puzzlekit-adapter-firebase.md)

Adapter tách biệt cho Firebase SDK, cung cấp `FirebaseBootstrap`, `FirebaseAnalyticsCollector` (`IAnalyticsCollector`) và `FirebaseCrashReporter` (`ICrashReporter`) cho `com.duktofn.puzzlekit-core`.

- **Package ID:** `com.duktofn.puzzlekit-adapter-firebase`
- **Phiên bản:** `0.3.0` (`#com.duktofn.puzzlekit-adapter-firebase@0.3.0`)
- **Assembly / Namespace:** `PuzzleKit.Adapters.Firebase`

---

## Cài đặt & ràng buộc SDK

### 1. Thêm gói UPM (`Packages/manifest.json`)

```json
{
  "dependencies": {
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#com.duktofn.puzzlekit-adapter-firebase@0.3.0"
  }
}
```

### 2. Cài Firebase Unity SDK chính thức (`>= 12.0.0`, đã kiểm chứng trực tiếp trên `14.3.0`)

Tải các gói `.tgz` cùng phiên bản từ [kho gói Unity của Google](https://developers.google.com/unity/archive) hoặc [trang release Firebase Unity SDK](https://github.com/firebase/firebase-unity-sdk/releases), rồi thêm qua **Window > Package Manager > + > Add package from tarball...** theo thứ tự:

1. `com.google.external-dependency-manager` (bỏ qua nếu LevelPlay đã cài sẵn EDM4U)
2. `com.google.firebase.app-14.3.0.tgz`
3. `com.google.firebase.analytics-14.3.0.tgz`
4. `com.google.firebase.crashlytics-14.3.0.tgz`

### 3. Quy tắc biên dịch Assembly (`PuzzleKit.Adapters.Firebase.asmdef`)

`defineConstraints` được để trống có chủ đích (`[]`) để cài từng phần (ví dụ chỉ Analytics mà không cần Crashlytics) vẫn biên dịch sạch. Từng file nguồn được bật riêng bằng `versionDefines` theo module:

| Gói UPM (`expression: "12.0.0"`) | Symbol tự động bật | Kiểu được biên dịch |
|---|---|---|
| `com.google.firebase.app` | `PUZZLEKIT_FIREBASE_APP` | `FirebaseBootstrap` |
| `com.google.firebase.analytics` | `PUZZLEKIT_FIREBASE_ANALYTICS` | `FirebaseAnalyticsCollector` |
| `com.google.firebase.crashlytics` | `PUZZLEKIT_FIREBASE_CRASHLYTICS` | `FirebaseCrashReporter` |

Nếu bạn cài Firebase bằng `.unitypackage` cũ thay vì tarball `.tgz`, hãy thêm `PUZZLEKIT_FIREBASE` vào **Player Settings > Scripting Define Symbols** (cả ba file đều chấp nhận `PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_<MODULE>`).

---

## Cấu hình trong `RootLifetimeScope`

Đăng ký `FirebaseBootstrap`, `FirebaseAnalyticsCollector`, `FirebaseCrashReporter` và một `IBootTask` ở Stage 2 để Firebase khởi tạo song song lúc boot rồi xả bộ đệm event/log ngay khi `FirebaseBootstrap.Ready` phát ra.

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

- `RootLifetimeScope.ConfigureCoreServices` tự inject toàn bộ `IAnalyticsCollector` đã đăng ký (`IReadOnlyList<IAnalyticsCollector>`) vào `AnalyticsService`.
- Đăng ký `FirebaseCrashReporter` trong `ConfigureGameServices` sẽ ghi đè `NoOpCrashReporter` mặc định của Core.

---

## Thiết lập config & checklist theo nền tảng

1. **File config Firebase:** Tải `google-services.json` (Android) và `GoogleService-Info.plist` (iOS) từ Firebase Console rồi đặt vào `Assets/` (không commit khóa production vào các gói template).
2. **Khớp Bundle / Package ID:** Đảm bảo `PlayerSettings.applicationIdentifier` trùng với `package_name` trong `google-services.json` và `BUNDLE_ID` trong `GoogleService-Info.plist`.
3. **Android:** Chạy **Assets > External Dependency Manager > Android Resolver > Resolve** sau khi thêm các gói `.tgz`; kiểm tra plugin Gradle của Crashlytics có tải file mapping native/IL2CPP khi build Release `.aab`.
4. **iOS:** Xác nhận bước phân giải CocoaPods của EDM4U tạo ra workspace (`Unity-iPhone.xcworkspace`) và Xcode chạy script upload dSYM của Crashlytics trong bản Release.

---

## Hành vi runtime, an toàn Release & xử lý lỗi

### Bộ đệm lúc khởi động & chuẩn hóa tham số

- **`FirebaseBootstrap.InitializeAsync(ct)`** gộp các lời gọi trùng, chạy `FirebaseApp.CheckAndFixDependenciesAsync()`, chuyển về main thread Unity (`UniTask.SwitchToMainThread()`), truy cập `FirebaseApp.DefaultInstance`, đặt `IsReady = true` và phát `Ready`. Khi lỗi sẽ log cảnh báo và trả `false`; khi bị hủy sẽ trả `false` lặng lẽ mà không chặn luồng boot.
- **`FirebaseAnalyticsCollector`** giữ tối đa **32** event trong bộ đệm (FIFO, tràn thì bỏ cái cũ nhất) cho tới khi `FirebaseBootstrap.Ready` bắn rồi tự động xả. Trước khi gọi `FirebaseAnalytics.LogEvent`, collector ép đúng giới hạn của Firebase:
  - Tên event và tham số cắt tối đa **40** ký tự.
  - Giá trị chuỗi cắt tối đa **100** ký tự.
  - Tối đa **25** tham số mỗi event.
  - Ánh xạ kiểu native: `string`, `long`, `int`, `double`, `float` -> `double`, `bool` -> `1L`/`0L`, còn lại dùng `ToString()`.
- **`FirebaseCrashReporter`** giữ tối đa **32** mục (`RecordException`, `SetCustomKey`, `Log`) cho tới khi `FirebaseBootstrap.Ready` bắn rồi xả sang `Firebase.Crashlytics.Crashlytics`.

### An toàn khi build Release

- `ReleaseMonetizationBuildGuard` chỉ bắt buộc adapter Ads/IAP; guard **không** báo lỗi nếu chưa nối Firebase (Core tự quay về `NoOpCrashReporter` và danh sách collector rỗng). Hãy tự kiểm tra đăng ký Firebase trong lớp con `RootLifetimeScope` và bọc `EditorConsoleAnalyticsCollector` trong `#if UNITY_EDITOR || PUZZLEKIT_DEBUG`.

### Lỗi thường gặp

| Triệu chứng | Nguyên nhân & cách sửa |
|---|---|
| Thiếu kiểu `FirebaseBootstrap` / collector | Bản `.tgz` Firebase đã cài `< 12.0.0`, hoặc cài qua `.unitypackage` mà chưa thêm define `PUZZLEKIT_FIREBASE`. |
| Event nằm mãi trong bộ đệm, không lên DebugView | Chưa gọi `FirebaseBootstrap.InitializeAsync(ct)` (thêm `FirebaseInitBootTask`), hoặc `CheckAndFixDependenciesAsync` trả trạng thái khác `Available` (kiểm tra Play Services trên máy/máy ảo). |
| Mất các event sớm nhất lúc mở app | Hơn 32 event/mục bị xếp hàng trước khi `FirebaseBootstrap.Ready` phát (giới hạn FIFO là `32`). Đặt `FirebaseInitBootTask` sớm trong `BootStage.NetworkAndSdk`. |
| Build Android báo thiếu `google-services.json` | File nằm ngoài `Assets/` hoặc `package_name` không khớp `PlayerSettings.applicationIdentifier`. |

---

[Wiki Home](Home.md) | [Core Wiki](com.duktofn.puzzlekit-core.md)
