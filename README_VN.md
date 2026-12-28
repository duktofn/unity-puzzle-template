# PuzzleKit

[Read the English version here](README.md)

Template làm game puzzle mobile trên Unity 6.7 LTS, chạy iOS và Android, màn hình dọc (`1080x2340`), dùng được cả URP 2D lẫn 3D.

Ý tưởng rất đơn giản: bạn không bao giờ phải sửa gói Core. Chỉ cần cài vào, chỉnh số liệu trong Game Editor, thay hình và âm thanh, rồi viết phần gameplay của riêng game mình.

## Các gói

> Tài liệu hướng dẫn sử dụng chi tiết và Wiki tiếng Việt cho từng gói nằm tại [Package Wiki (Tiếng Việt)](docs/wiki/vi/Home.md) ([English](docs/wiki/Home.md)).

| Gói | Làm gì | Có cần không? |
|---|---|---|
| `com.duktofn.puzzlekit-core` | Phần nền: lưu game an toàn, Coin/Gem, túi đồ và booster, điểm danh Daily/Weekly chống chỉnh đồng hồ, sự kiện và ưu đãi có thời hạn, âm thanh, rung, song ngữ Anh/Việt, hàng đợi popup, cập nhật level qua CDN, analytics và menu debug cho QA. | Bắt buộc |
| `com.duktofn.puzzlekit-game-feel` | Hiệu ứng UI dùng PrimeTween (`UIGameFeelPreset`, `UIGameFeelPlayer`) và hiệu ứng xu bay/văng dạng pool (`CurrencyFlyAnimation`, `CurrencyScatterAnimation`). | Tùy chọn (cần PrimeTween) |
| `com.duktofn.puzzlekit-ui-layout` | Bộ layout & view UI màn hình dọc (`1080x2340`): Loading, Main Menu mở rộng N tab động (Shop placeholder / Home / Settings có `TMP_Dropdown` chọn ngôn ngữ + `SetTabVisible`), 2 cột nút popup cuộn chống tràn + bộ điều phối `HomePopupCoordinator` (`IHomePopup`), popup Daily/Weekly Login ở Home, Gameplay HUD + booster, intro độ khó Dễ/Khó/Siêu khó, Pause và Win/Lose 2 pha, kèm công cụ tạo prefab/scene preview (text tĩnh đều là `Image`). | Tùy chọn (cần Game Feel) |
| `com.duktofn.puzzlekit-game-editor` | Cửa sổ công cụ (`Window > PuzzleKit > Game Editor`) để quản lý level, giá Shop, phần thưởng, tần suất quảng cáo, bản dịch, chơi thử, kiểm tra level có giải được không và xuất file lên CDN. Không cần mở code. | Nên cài |
| `com.duktofn.puzzlekit-adapter-levelplay` | Quảng cáo LevelPlay (Rewarded, Interstitial, Banner) và hộp thoại xin quyền ATT/GDPR. | Khi có quảng cáo |
| `com.duktofn.puzzlekit-adapter-unityiap` | Mua hàng trong app qua Unity IAP v5 trên Google Play và App Store, có Restore Purchases cho iOS. | Khi có IAP |
| `com.duktofn.puzzlekit-adapter-firebase` | Gửi event lên Firebase Analytics và crash lên Crashlytics. | Khi dùng Firebase |

## Cài đặt

Bạn cần Unity `6000.7.0f1` với template URP (2D hoặc 3D), và máy đã cài Git để Unity tải gói từ GitHub.

### 1. Sửa `manifest.json`

Mở `Packages/manifest.json` trong dự án mới và thêm các gói bạn muốn vào `dependencies`. Lưu ý khối `scopedRegistries` và `com.kyrylokuzyk.primetween` chỉ cần khi bạn cài `com.duktofn.puzzlekit-game-feel` (không bắt buộc cho `com.duktofn.puzzlekit-core`):

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM / npmjs (PrimeTween)",
      "url": "https://registry.npmjs.org",
      "scopes": ["com.kyrylokuzyk"]
    }
  ],
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.kyrylokuzyk.primetween": "1.5.3",

    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#v0.4.0",
    "com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#v0.4.0",
    "com.duktofn.puzzlekit-ui-layout": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-ui-layout#com.duktofn.puzzlekit-ui-layout@0.2.0",
    "com.duktofn.puzzlekit-game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-editor#v0.4.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#v0.4.0",
    "com.duktofn.puzzlekit-adapter-unityiap": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-unityiap#v0.4.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#v0.4.0"
  }
}
```

Chưa cần hiệu ứng UI game-feel, quảng cáo, IAP hay Firebase thì bỏ dòng tương ứng (nếu bỏ `com.duktofn.puzzlekit-game-feel`, có thể bỏ luôn `scopedRegistries` và `com.kyrylokuzyk.primetween`). Dự án vẫn chạy được, dùng bản giả lập trong Editor.

Lưu file rồi quay lại Unity. Nếu có cảnh báo về scoped registry hay nguồn không chính thức, cứ đóng hộp thoại.

### 2. Cài SDK bên thứ ba

Chỉ làm với những adapter bạn đã thêm.

- **LevelPlay:** trong Package Manager, mục Unity Registry, cài `Ads Mediation` (`com.unity.services.levelplay`, từ `9.5.0`).
- **Unity IAP:** cũng trong Unity Registry, cài `In-App Purchasing` (`com.unity.purchasing`, bản `5.x`).
- **Firebase:**
  1. Tải các gói sau từ [kho gói Unity của Google](https://developers.google.com/unity/archive) hoặc [trang release của Firebase Unity SDK](https://github.com/firebase/firebase-unity-sdk/releases), các gói Firebase phải cùng phiên bản (ví dụ `14.3.0`):
     - `com.google.external-dependency-manager` (bỏ qua nếu LevelPlay đã cài sẵn)
     - `com.google.firebase.app-14.3.0.tgz`
     - `com.google.firebase.analytics-14.3.0.tgz`
     - `com.google.firebase.crashlytics-14.3.0.tgz`
  2. Trong Package Manager, chọn **+ > Add package from tarball** và thêm lần lượt theo thứ tự trên.
  3. Kéo `google-services.json` (Android) và `GoogleService-Info.plist` (iOS) tải từ Firebase Console vào `Assets/`.

Adapter Firebase sẽ tự nhận SDK.

### 3. Kiểm tra lại

Mở **Window > PuzzleKit > Setup & Dependency Validator** và bấm **Re-Validate**. Thấy `0 errors` là ổn.

Sau đó chạy **Tools > PuzzleKit > Apply Mobile URP Defaults** để có cấu hình đồ họa nhẹ cho mobile (tắt HDR, bật SRP Batcher).

## Chạy thử scene demo

Dự án mẫu có sẵn một scene UI kiểu casual để bạn cảm nhận các hiệu ứng.

1. Mở thư mục `Project/` bằng Unity.
2. Mở `Assets/Starter/Scenes/UIGameFeelDemo.unity`. Không thấy thì tạo lại bằng **Tools > PuzzleKit > Build UI Game Feel Demo Scene**.
3. Chỉnh Game View về tỉ lệ dọc của điện thoại, ví dụ `1080x2340`, rồi bấm Play.

Những thứ nên thử:

- **Home:** bấm **PLAY** để xem nút nhún, thanh tiến độ chạy và sáu đồng xu bay lên HUD. **Popup Queue (x3)** mở Special Deal, Daily Reward và Notice theo thứ tự ưu tiên. **Error Shake** là phản hồi khi không đủ tiền.
- **Shop:** đổi 10 Gem lấy 500 Coin (thiếu Gem thì thẻ sẽ rung), hoặc thử Gem Pack, Remove Ads và Restore Purchases. Trong Editor, việc mua chỉ là giả lập.
- **Settings:** chỉnh Music và SFX, bật tắt rung, và đổi qua lại giữa tiếng Anh với tiếng Việt ngay tại chỗ.

Bấm `Esc` để đóng popup hoặc hiện hộp xác nhận thoát, giống nút Back trên Android. Bấm `F1` (trên điện thoại thì giữ góc trên trái hoặc chạm ba ngón) để mở menu debug: cộng tiền, tua thời gian, xóa save, xem log analytics và FPS/RAM.

## Dùng hàng ngày

### Game Editor

Mở **Window > PuzzleKit > Game Editor**.

Ở tab **Levels**, bạn chọn thư mục level (chẳng hạn `Assets/Demo2D/Levels`), rồi thêm, nhân bản, đổi thứ tự, gắn độ khó và sửa bàn chơi. Ngoài ra còn có:

- **Validate:** kiểm tra dữ liệu level.
- **Check Solvable** hoặc **Batch Solve All:** cho bot kiểm tra level có qua được không và cần ít nhất bao nhiêu nước.
- **Playtest Level:** vào chơi luôn level đang chọn.
- **Publish CDN Bundle:** xuất `levels_manifest.json`, `remote_config.json` và `levels/*.json`. Tải thư mục đó lên Cloudflare R2, S3 hoặc GitHub Pages là người chơi nhận được level mới mà không cần cập nhật app.

Các tab còn lại dùng để cấu hình:

- **Economy & Shop:** tên tiền tệ, số dư ban đầu, các gói đổi `Gem → Coin`.
- **Rewards:** bật tắt riêng Daily và Weekly, kể cả tính năng cứu streak.
- **Events & Deals:** lịch cố định theo giờ UTC hoặc đếm ngược cho từng người (ví dụ ưu đãi 24 giờ sau khi qua Level 5).
- **Ads & IAP:** `minLevel`, `firstAdDelay`, `cooldownBetweenInterstitials`, `cooldownAfterRewarded`, Product ID trên store, và chế độ Remove Ads (`DisableForcedAdsOnly` hoặc `AdFreeWithRewardCaps`).
- **Localization:** bảng dịch Anh/Việt nằm ở `Assets/Starter/Localization/starter_localization.csv`, sửa bằng Excel hay Google Sheets cũng được.
- **Remote Config:** ghi đè từ xa giá bằng tiền trong game, tần suất quảng cáo và sự kiện, publish cùng với level.

### Giao diện và cảm giác bấm

Các asset này nằm trong `Assets/Starter/Configs/`:

- `UIGameFeelPreset.asset`: độ nhún của nút, độ nảy của popup, tốc độ chạy số, độ rung khi báo lỗi.
- `UIThemeConfig.asset`: màu sắc, font TextMeshPro, hình nút và khung.
- `PopupPriorityConfig.asset`: thứ tự popup ở màn hình Home.
- `AudioConfig.asset`: nhạc nền, tiếng bấm nút và `PuzzleKitAudioMixer.mixer`.

Với mixer, nhớ expose volume của ba group `Master`, `Music`, `SFX` và đặt đúng tên `MasterVolume`, `MusicVolume`, `SfxVolume`.

### Build

Tất cả nằm trong **Tools > PuzzleKit > Build**.

- **Android Dev (.apk)** và **iOS Dev (Xcode)** để test nội bộ, có kèm menu debug.
- **Android Release (.aab)** và **iOS Release (Xcode)** để đưa lên store. Bản này bỏ menu debug, tự tăng `versionCode`/`buildNumber`, và không cho build nếu thiếu service Ads hoặc IAP thật.

## Đọc thêm

- [Checklist tạo game mới](docs/NEW_GAME_CHECKLIST.md)
- [Đặc tả kiến trúc](docs/TEMPLATE_SPEC.md)
- [Mục lục mã nguồn](codebase.md)

Muốn xem ví dụ chạy được mà không đụng vào Core thì mở `Project/Assets/Demo2D` (Lights-Out 2D kèm solver) và `Project/Assets/Demo3D` (Stack-Sort 3D kèm solver).