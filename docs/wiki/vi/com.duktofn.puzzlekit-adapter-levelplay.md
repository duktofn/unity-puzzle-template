# Adapter LevelPlay (`com.duktofn.puzzlekit-adapter-levelplay`)

[Read the English version](../com.duktofn.puzzlekit-adapter-levelplay.md)

Adapter tách biệt cho LevelPlay SDK 9.5+, triển khai `IAdService` và `IConsentService` từ `com.duktofn.puzzlekit-core`.

- **Package ID:** `com.duktofn.puzzlekit-adapter-levelplay`
- **Phiên bản:** `0.3.0` (`#com.duktofn.puzzlekit-adapter-levelplay@0.3.0`)
- **Assembly / Namespace:** `PuzzleKit.Adapters.LevelPlay`

---

## Cài đặt & ràng buộc SDK

### 1. Thêm gói UPM (`Packages/manifest.json`)

```json
{
  "dependencies": {
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#com.duktofn.puzzlekit-adapter-levelplay@0.3.0"
  }
}
```

### 2. Cài LevelPlay SDK

1. Trong **Window > Package Manager** (Unity Registry), cài **Ads Mediation** (`com.unity.services.levelplay`, phiên bản `>= 9.5.0`; đã kiểm chứng trên `9.7.1`).
2. Cài thêm **External Dependency Manager for Unity (EDM4U)** (`com.unity.external-dependency-manager`) khi tích hợp adapter mạng mediation bên thứ ba (phân giải Android Gradle / iOS CocoaPods).

### 3. Quy tắc biên dịch Assembly (`PuzzleKit.Adapters.LevelPlay.asmdef`)

| Thiết lập | Giá trị | Hành vi |
|---|---|---|
| `references` | `PuzzleKit.Core.Runtime`, `UniTask`, `Unity.LevelPlay` | Chỉ tham chiếu contract của Core và LevelPlay SDK |
| `defineConstraints` | `["PUZZLEKIT_LEVELPLAY"]` | Bỏ qua assembly cho tới khi define được kích hoạt |
| `versionDefines` | `com.unity.services.levelplay` `expression: "9.5.0"` -> `PUZZLEKIT_LEVELPLAY` | UPM tự bật define khi cài LevelPlay `>= 9.5.0` |

Không cần thêm Scripting Define thủ công khi cài qua UPM.

---

## Cấu hình trong `RootLifetimeScope`

Tạo lớp con từ `RootLifetimeScope` trong scene Boot và override `ConfigureMonetizationServices(IContainerBuilder)`. Dùng lambda factory vì `LevelPlayConsentService` và `LevelPlayAdService` có tham số tùy chọn (VContainer không dùng giá trị mặc định của C# khi inject qua constructor).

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

### Chỉ khởi tạo LevelPlay sau khi có Consent

`ConsentAndIapBootTask` (`BootStage.NetworkAndSdk`, `Order = 40`) chạy `IConsentService.RequestConsentAsync(ct)` để áp dụng `SetCOPPA` / `SetGDPRConsent` và chờ ATT trên iOS. Vì `BootRunner` chạy song song các task ở Stage 2 và `IAdService` không có hàm `InitializeAsync`, hãy gọi `LevelPlayAdService.InitializeAsync(ct)` từ một object `DontDestroyOnLoad` (hoặc controller ở scene sau Boot — **không** đặt trên `MonoBehaviour` của scene Boot vì `BootRunner.RunAsync` sẽ unload scene này khi chuyển sang Home/Gameplay). Chỉ khởi tạo khi `consentService.Status != ConsentStatus.Unknown`, và đăng ký `BackgroundRetryRunner.OperationSucceeded` theo `ConsentAndIapBootTask.RetryKey` nếu trạng thái vẫn là `Unknown`:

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

(Nhớ hủy đăng ký `OnRetrySucceeded` khi teardown/dispose nếu retry không bao giờ kích hoạt.) Đừng gọi `IConsentService.RequestConsentAsync(ct)` lần thứ hai từ một boot task khác — `LevelPlayConsentService` không chống gọi lặp cho `_consentFlow`.

---

## Thiết lập config & checklist theo nền tảng

### 1. Asset `LevelPlayConfig`

Tạo qua **Assets > Create > PuzzleKit > Config > LevelPlay Config** (`fileName: LevelPlayConfig`) và lưu ngoài `Packages/com.duktofn.puzzlekit-core`.

| Trường | Mục đích |
|---|---|
| `androidAppKey`, `iosAppKey` | Tự chọn qua `ActiveAppKey` (`UNITY_IOS` hoặc Android) |
| `androidRewardedAdUnitId`, `iosRewardedAdUnitId` | Tự chọn qua `ActiveRewardedAdUnitId` |
| `androidInterstitialAdUnitId`, `iosInterstitialAdUnitId` | Tự chọn qua `ActiveInterstitialAdUnitId` |
| `androidBannerAdUnitId`, `iosBannerAdUnitId` | Tự chọn qua `ActiveBannerAdUnitId` (`BANNER`, `BottomCenter`, `RespectSafeArea = true`) |
| `enableBanner` | Phải bật `true` (cùng với `AdsConfig.bannerEnabled`) thì mới tạo banner |
| `enableTestSuiteInDev` | Gán `is_test_suite = "enable"` trước `Init` khi có `PUZZLEKIT_DEBUG \|\| DEBUG \|\| UNITY_EDITOR` |

### 2. Ghép cặp với `AdsConfig` của Core

- `AdsConfig.childDirected`: Truyền vào `LevelPlayPrivacySettings.SetCOPPA(childDirected)`. Khi `true`, `LevelPlayConsentService` bỏ qua `_consentFlow` và áp dụng `ConsentStatus.NotRequired`.
- `AdsConfig.bannerEnabled` & hiển thị lần đầu: `LevelPlayAdService` chỉ tạo banner khi có yêu cầu hiển thị (lazy), nên hãy gọi `AdsManager.RefreshBanner()` (hoặc `IAdService.SetBannerVisible(true)`) sau khi boot và `LevelPlayAdService.InitializeAsync` hoàn tất.
- `AdsConfig.removeAdsProductId` & `removeAdsMode`: Do `AdsManager` quản lý; khi mua Remove Ads, `EntitlementChangedMessage` sẽ được phát ra và tự ẩn banner qua `SetBannerVisible(false)`.
- Dữ liệu doanh thu từng lần hiển thị ILRD (`OnAdImpressionDataReady`) tự gửi event `ad_impression` (`ad_platform = "LevelPlay"`, `ad_source`, `ad_format`, `ad_unit_name`, `placement`, `currency = "USD"`, `value`) vào `IAnalyticsService` trên main thread.

### 3. Checklist Android & iOS

- **Android:** Điền App Key & Ad Unit ID trong `LevelPlayConfig`, cài adapter mạng mediation trong LevelPlay Network Manager, chạy EDM4U Android Resolver và thêm AdMob App ID nếu bật mediation AdMob.
- **iOS:** Thêm `NSUserTrackingUsageDescription` vào `Info.plist`, bổ sung các SKAdNetwork ID cần thiết, gắn `iosAttRequester` cho `LevelPlayConsentService` và nối nút cài đặt quyền riêng tư trong Settings với `IConsentService.RequiresPrivacyOptions` / `ShowPrivacyOptionsAsync(ct)`.

---

## An toàn khi build Release & xử lý lỗi

### Các cơ chế bảo vệ khi build Release

- `ReleaseMonetizationBuildGuard` (`IPreprocessBuildWithReport`, `IProcessSceneWithReport`) chặn bản build không phải Development nếu:
  - Đang bật define `PUZZLEKIT_ALLOW_FAKE_MONETIZATION` hoặc `PUZZLEKIT_DEBUG`.
  - Không có triển khai `IAdService` thật (khác Fake) nào được biên dịch vào player assembly.
  - Bất kỳ `RootLifetimeScope` nào trong các scene được bật không tạo lớp con từ `RootLifetimeScope` và override `ConfigureMonetizationServices`.
- `FakeAdService` và `FakeConsentService` ném `InvalidOperationException` nếu bị khởi tạo trong bản Release.

### Chống trao thưởng khi đóng sớm & an toàn vòng đời

- `LevelPlayAdService` theo dõi thế hệ hiển thị (`_rewardedShowGeneration` và `_rewardEarnedGeneration`). `ShowRewardedAsync` chỉ trả `AdResult.Completed` **khi** `OnAdRewarded` đã bắn cho đúng lượt hiển thị đó trước `OnAdClosed`; ngược lại trả `AdResult.ClosedEarly` và `AdsManager` không cộng thưởng.
- Tải lỗi sẽ tự thử lại theo backoff mũ có trần (`2s` đến `32s` qua `DelayType.Realtime`), và hủy sạch trong `Dispose()`.
- `Dispose()` hủy đăng ký toàn bộ callback SDK, gọi `DestroyAd()` cho Rewarded, Interstitial, Banner và hoàn tất các tác vụ show đang chờ bằng `AdResult.Canceled`.

### Lỗi thường gặp

| Triệu chứng | Nguyên nhân & cách sửa |
|---|---|
| Không tìm thấy kiểu `LevelPlayAdService` | Thiếu `com.unity.services.levelplay` hoặc bản `< 9.5.0`, khiến `PUZZLEKIT_LEVELPLAY` chưa được định nghĩa. Nâng lên `>= 9.5.0`. |
| Banner không bao giờ hiện | Kiểm tra cả `LevelPlayConfig.enableBanner` lẫn `AdsConfig.bannerEnabled` đều là `true`, đã điền `ActiveBannerAdUnitId`, `AdsManager.HasRemoveAds()` là `false`, và đã gọi `AdsManager.RefreshBanner()` (hoặc `IAdService.SetBannerVisible(true)`) sau khi boot/khởi tạo LevelPlay xong. |
| Nút Privacy Options trong Settings luôn ẩn | `LevelPlayConsentService.RequiresPrivacyOptions` chỉ trả `true` khi constructor nhận `privacyOptionsFlow != null`. |
| Consent kẹt ở `ConsentStatus.Unknown` | `consentFlow` bị `null` hoặc trả `Unknown`; `ConsentAndIapBootTask` đã lên lịch thử lại nền với key `"iap_init"`. |

---

[Wiki Home](Home.md) | [Core Wiki](com.duktofn.puzzlekit-core.md)
