# PuzzleKit — Bộ Template Làm Game Puzzle Mobile cho Unity 6.7 LTS

Bộ khung tái sử dụng cho game puzzle mobile (iOS & Android, dọc `1080x2340`, hỗ trợ cả 2D và 3D URP).
**Nguyên tắc vàng:** Bạn **không cần sửa bất kỳ dòng code nào trong gói Core** — chỉ việc cài gói, chỉnh số liệu trong giao diện Game Editor, thay hình/âm thanh và viết phần gameplay riêng của game bạn.

---

## 1. Trong kho này có những gói UPM nào?

| Gói (Package) | Dùng để làm gì? (Dễ hiểu) | Bắt buộc? |
|---|---|---|
| `com.duktofn.puzzlekit-core` | **Trái tim của game:** Lưu game chống mất dữ liệu, Tiền (Coin/Gem), Túi đồ/Booster, Điểm danh Daily/Weekly chống chỉnh đồng hồ máy, Event/Deal đếm ngược, Âm thanh, Rung, Đa ngôn ngữ (EN/VI), Popup theo thứ tự ưu tiên, Hiệu ứng UI nảy/bay tiền, Load level online từ CDN, Analytics, Menu Debug QA. | **Bắt buộc** |
| `com.duktofn.puzzlekit-game-editor` | **Cửa sổ công cụ trong Unity** (`Window > PuzzleKit > Game Editor`) để bạn thêm/sửa/xóa level, chỉnh giá Shop, chỉnh thưởng Daily/Weekly, chỉnh tần suất quảng cáo, sửa chữ EN/VI, bấm **Playtest** 1 click, kiểm tra level có giải được không, và xuất file đẩy lên CDN — **không cần mở code**. | **Nên cài** |
| `com.duktofn.puzzlekit-adapter-levelplay` | Cầu nối tới **Quảng cáo LevelPlay** (Rewarded, Interstitial, Banner + hỏi quyền riêng tư ATT/GDPR). | Khi bật Ads |
| `com.duktofn.puzzlekit-adapter-unityiap` | Cầu nối tới **Nạp tiền trong game (Unity IAP v5)** cho Google Play & App Store (có nút Restore Purchases cho iOS). | Khi bật IAP |
| `com.duktofn.puzzlekit-adapter-firebase` | Cầu nối gửi chỉ số người chơi lên **Firebase Analytics** và báo lỗi crash lên **Firebase Crashlytics**. | Khi dùng Firebase |

---

## 2. Cách cài đặt vào một dự án Unity mới (Từng bước cho người không hay code)

### Yêu cầu trước khi cài
- **Unity `6000.7.0f1`** (Unity 6.7 LTS), template **URP** (2D hoặc 3D đều được).
- Máy đã cài **Git** (để Unity tự tải gói từ GitHub).

### Bước 1: Mở file `manifest.json` của dự án game mới
1. Vào thư mục dự án Unity mới của bạn → mở thư mục **`Packages`**.
2. Mở file **`manifest.json`** bằng Notepad / VS Code.
3. Thêm đoạn `scopedRegistries` (cho PrimeTween) và các dòng gói cần dùng vào mục `dependencies`:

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

    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#v0.2.0",
    "com.duktofn.puzzlekit-game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-editor#v0.2.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#v0.2.0",
    "com.duktofn.puzzlekit-adapter-unityiap": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-unityiap#v0.2.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#v0.2.0"
  }
}
```

> **Mẹo:**
> - Nếu game bạn chưa cần Quảng cáo / IAP / Firebase thì có thể bỏ 3 dòng `adapters.*` tương ứng — dự án vẫn chạy bình thường bằng chế độ giả lập (Fake) trong Editor.
> - Lưu file `manifest.json` lại rồi quay vào cửa sổ Unity Editor để Unity tự tải về (nếu hiện hộp thoại cảnh báo *"Importing a scoped registry"* hoặc *"Unofficial Unity Source"*, cứ bấm **OK / Close**).

### Bước 2: Cài SDK gốc của bên thứ 3 (chỉ cần làm nếu bạn dùng gói Adapter tương ứng)
- **Quảng cáo LevelPlay:** Mở **Window > Package Manager** → chọn **Unity Registry** → tìm **`Ads Mediation`** (`com.unity.services.levelplay`, từ bản `9.5.0` trở lên) → bấm **Install**.
- **Nạp tiền Unity IAP:** Trong **Unity Registry** → tìm **`In-App Purchasing`** (`com.unity.purchasing`, bản `5.x`) → bấm **Install**.
- **Firebase Analytics & Crashlytics:**
  1. Tải 4 file `.tgz` chính thức từ [Google Packages for Unity Archive](https://developers.google.com/unity/archive) (hoặc [Firebase Unity SDK Releases](https://github.com/firebase/firebase-unity-sdk/releases)), cùng 1 phiên bản (ví dụ `14.3.0`):
     - `com.google.external-dependency-manager` *(bỏ qua nếu đã cài LevelPlay)*
     - `com.google.firebase.app-14.3.0.tgz`
     - `com.google.firebase.analytics-14.3.0.tgz`
     - `com.google.firebase.crashlytics-14.3.0.tgz`
  2. Trong Unity mở **Window > Package Manager** → bấm dấu **`+`** góc trên trái → chọn **Add package from tarball...** và chọn lần lượt theo đúng thứ tự trên.
  3. Tải file `google-services.json` (Android) và `GoogleService-Info.plist` (iOS) từ Firebase Console rồi kéo thả vào thư mục `Assets/`.
  4. Gói `com.duktofn.puzzlekit-adapter-firebase` sẽ **tự động nhận diện và kích hoạt** (không cần sửa code).

### Bước 3: Kiểm tra cài đặt có bị thiếu gì không
1. Trên thanh menu Unity, bấm **Window > PuzzleKit > Setup & Dependency Validator**.
2. Bấm **Re-Validate**.
3. Nếu hiện **`0 errors`** là bạn đã cài chuẩn 100%!
4. Bấm thêm **Tools > PuzzleKit > Apply Mobile URP Defaults** để tự cấu hình đồ họa nhẹ tối ưu cho mobile (tắt HDR, bật SRP Batcher).

---

## 3. Cách trải nghiệm ngay Scene UI Demo (Test Game Feel)

Trong dự án mẫu (`Project/` của repo này) đã dựng sẵn 1 scene UI phong cách puzzle casual hoàn chỉnh để bạn bấm thử mọi hiệu ứng:

1. Mở dự án tại thư mục **`Project/`** trong Unity `6000.7.0f1`.
2. Mở scene **`Assets/Starter/Scenes/UIGameFeelDemo.unity`** *(nếu chưa thấy, bấm menu **Tools > PuzzleKit > Build UI Game Feel Demo Scene** để tự tạo lại trong 1 giây)*.
3. Chuyển cửa sổ **Game View** sang tỉ lệ dọc điện thoại (ví dụ **`1080x2340`** hoặc **19.5:9 Portrait**).
4. Bấm nút **Play (▶)** và trải nghiệm trực tiếp:
   - **Tab Home:**
     - Bấm nút **PLAY** màu xanh lá: cảm nhận nút lún + bật nảy, thanh tiến độ chạy mượt, **6 đồng vàng bay vút lên thanh HUD**, thanh Coin nảy lên và số tiền chạy tăng dần.
     - Bấm **Popup Queue (x3)**: xem hệ thống hàng đợi mở lần lượt 3 popup (Special Deal → Daily Reward → Notice) theo đúng thứ tự ưu tiên, nền mờ dần và hộp thoại bật đàn hồi.
     - Bấm **Error Shake**: xem hiệu ứng rung lắc báo lỗi / không đủ tiền.
   - **Tab Shop:**
     - Bấm đổi **10 Gems → 500 Coins** (đủ Gem thì bay tiền vàng; hết Gem thì thẻ tự rung báo lỗi).
     - Bấm mua **Gem Pack** / **Remove Ads** / **Restore Purchases** (chạy giả lập IAP mượt mà ngay trong Editor).
   - **Tab Settings:**
     - Kéo thanh **Music / SFX**, bật/tắt **Haptics**.
     - Bấm **Language (`< EN / VI >`)**: toàn bộ chữ trên màn hình đổi tức thì giữa Tiếng Anh và Tiếng Việt!
   - **Phím `Esc`:** Đóng popup đang mở hoặc hiện popup xác nhận thoát (mô phỏng nút Back Android).
   - **Phím `F1`** (hoặc giữ góc trên trái màn hình / chạm 3 ngón trên điện thoại): Mở **Menu Debug QA** để cộng tiền/Gem, tua thời gian ảo (`+1h`, `+1d`), xóa save, xem log Analytics và FPS/RAM.

---

## 4. Hướng dẫn sử dụng hàng ngày (Không cần viết code)

### A. Chỉnh toàn bộ cấu hình game tại 1 chỗ duy nhất — **Game Editor**
Mở **Window > PuzzleKit > Game Editor**:
- **Tab `Levels`:**
  - Chọn thư mục chứa level trong `Assets/` (ví dụ `Assets/Demo2D/Levels` hoặc `Assets/Demo3D/Levels`).
  - Thêm mới, nhân bản, đổi thứ tự lên/xuống, gắn độ khó, chỉnh trực tiếp bàn chơi trên giao diện.
  - Bấm **Validate** để kiểm tra dữ liệu level có lỗi không.
  - Bấm **Check Solvable** hoặc **Batch Solve All** để bot tự chạy kiểm tra xem level có giải được không và cần tối thiểu bao nhiêu nước đi.
  - Bấm **Playtest Level** để vào chơi thử ngay level đang chọn.
  - Bấm **Publish CDN Bundle** để xuất gọn 1 thư mục (`levels_manifest.json`, `remote_config.json`, `levels/*.json`) — chỉ việc tải thư mục đó lên Cloudflare R2 / AWS S3 / GitHub Pages là người chơi tự nhận level mới mà **không cần update app lên Store**.
- **Các Tab Config (`Economy & Shop`, `Rewards`, `Events & Deals`, `Ads & IAP`, `Localization`, `Remote Config`):**
  - Chỉnh trực tiếp mọi thông số trên Inspector ngay trong cửa sổ Game Editor:
    - **Economy & Shop:** Tên/số dư ban đầu của Coin/Gem, các gói đổi `Gem → Coin`.
    - **Rewards:** Bật/tắt độc lập **Daily Reward** và **Weekly Reward** (kèm bật/tắt cơ chế cứu chuỗi Streak Recovery).
    - **Events & Deals:** Đặt lịch khuyến mãi theo ngày giờ UTC cố định hoặc đếm ngược cá nhân (ví dụ mở bán 24h sau khi qua Level 5).
    - **Ads & IAP:** Đặt `minLevel` bắt đầu hiện quảng cáo xen kẽ, thời gian giãn cách (`firstAdDelay`, `cooldownBetweenInterstitials`, `cooldownAfterRewarded`), chọn chế độ **Remove Ads** (`DisableForcedAdsOnly` hoặc `AdFreeWithRewardCaps` có giới hạn ngày), điền Product ID của Store.
    - **Localization:** Chỉnh bảng dịch EN/VI (`Assets/Starter/Localization/starter_localization.csv` — mở bằng Excel/Google Sheets sửa cực nhanh).
    - **Remote Config:** Sửa đè giá tiền tệ, tần suất quảng cáo, bật/tắt Event từ xa rồi Publish chung với CDN.

### B. Đổi giao diện & độ "sướng tay" (Game Feel) mà không sửa code
Mở thư mục **`Assets/Starter/Configs/`** trong cửa sổ Project:
- **`UIGameFeelPreset.asset`:** Chỉnh độ lún của nút bấm, độ đàn hồi của popup, tốc độ chạy số tiền, độ rung khi báo lỗi.
- **`UIThemeConfig.asset`:** Đổi bảng màu chủ đạo, font TextMeshPro, hình nền nút/khung.
- **`PopupPriorityConfig.asset`:** Kéo thả thứ tự ưu tiên các popup tự hiện khi người chơi về màn hình Home.
- **`AudioConfig.asset`:** Kéo nhạc nền, âm thanh bấm nút và `PuzzleKitAudioMixer.mixer` vào đây. *(Mẹo: mở cửa sổ Audio Mixer trong Unity, chuột phải vào Volume của 3 nhóm `Master`, `Music`, `SFX` → chọn **Expose to script** và đặt tên đúng `MasterVolume`, `MusicVolume`, `SfxVolume`.)*

### C. Tạo bản Build Android & iOS chuẩn Store
Trên thanh menu Unity:
- **Build test nội bộ (có sẵn Menu Debug `F1`):**
  - `Tools > PuzzleKit > Build > Android Dev (.apk)`
  - `Tools > PuzzleKit > Build > iOS Dev (Xcode)`
- **Build phát hành lên Store (tự động xóa Menu Debug, tự tăng `versionCode`/`buildNumber`, và TỰ CHẶN nếu bạn lỡ quên gắn Ads/IAP thật):**
  - `Tools > PuzzleKit > Build > Android Release (.aab)`
  - `Tools > PuzzleKit > Build > iOS Release (Xcode)`

---

## 5. Tài liệu kỹ thuật chi tiết (cho lập trình viên khi làm gameplay mới)
- [Checklist tạo game mới Zero-Core-Edit](docs/NEW_GAME_CHECKLIST.md)
- [Đặc tả kiến trúc PuzzleKit](docs/TEMPLATE_SPEC.md)
- [Mục lục toàn bộ mã nguồn](codebase.md)
- 2 bản mẫu tham khảo độc lập (không sửa Core): `Project/Assets/Demo2D` (2D Lights-Out + Solver) và `Project/Assets/Demo3D` (3D Stack-Sort + Solver).
