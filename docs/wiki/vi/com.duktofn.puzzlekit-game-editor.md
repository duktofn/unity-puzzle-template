# PuzzleKit Game Editor (`com.duktofn.puzzlekit-game-editor`)

[Read the English version](../com.duktofn.puzzlekit-game-editor.md)

Cửa sổ Unity Editor dạng module để biên tập gói level, chỉnh sửa các ScriptableObject config dùng chung của Core, chạy kiểm tra khả năng giải level bất đồng bộ, chơi thử 1 chạm và xuất bundle level lên CDN theo cơ chế atomic.

## Thông tin gói & Cài đặt

| Trường | Giá trị |
|---|---|
| **Package ID** | `com.duktofn.puzzlekit-game-editor` |
| **Version** | `0.3.0` |
| **Unity** | `6000.7` (`6000.7.0f1` LTS) |
| **Assembly** | `PuzzleKit.GameEditor.Editor` (chỉ chạy trong Editor, namespace `PuzzleKit.GameEditor`) |
| **Declared Dependencies** | `com.duktofn.puzzlekit-core` (`0.3.0`) |
| **Required Peer Packages** | `com.cysharp.unitask` (`2.5.12`), kèm peer của Core là `jp.hadashikick.vcontainer` (`1.20.0`) |

Thêm vào `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=Packages/com.duktofn.puzzlekit-game-editor#com.duktofn.puzzlekit-game-editor@0.3.0"
  }
}
```

---

## Bắt đầu nhanh

Tạo một `.asmdef` chỉ chạy trong Editor trong thư mục game của bạn, tham chiếu tới `PuzzleKit.GameEditor.Editor`, `PuzzleKit.Core.Runtime`, `UniTask`, và assembly runtime của game. `PuzzleKitGameEditorWindow` sẽ tự động tìm tất cả các class cụ thể có constructor public không tham số thông qua Unity `TypeCache`.

### 1. Thêm Inspector level tùy chỉnh (`IGameLevelEditorModule`)

```csharp
using PuzzleKit.GameEditor;
using UnityEditor;
using UnityEngine;

namespace MyGame.Editor
{
    public sealed class MyLevelEditorModule : IGameLevelEditorModule
    {
        public string DisplayName => "My Puzzle";

        public string CreateDefaultPayloadJson()
        {
            return JsonUtility.ToJson(new MyLevelData { width = 4, height = 4, maxMoves = 5 }, true);
        }

        public bool ValidatePayload(string json, out string error)
        {
            MyLevelData data = JsonUtility.FromJson<MyLevelData>(json);
            if (data == null || data.width <= 0 || data.height <= 0)
            {
                error = "Invalid grid dimensions.";
                return false;
            }

            error = null;
            return true;
        }

        public void OnDrawLevelInspector(LevelDocument doc)
        {
            MyLevelData data = JsonUtility.FromJson<MyLevelData>(doc.PayloadJson ?? "{}");
            EditorGUI.BeginChangeCheck();
            data.maxMoves = Mathf.Max(1, EditorGUILayout.IntField("Max Moves", data.maxMoves));
            if (EditorGUI.EndChangeCheck())
            {
                doc.PayloadJson = JsonUtility.ToJson(data, true);
                doc.IsDirty = true;
            }
        }
    }
}
```

### 2. Thêm bộ kiểm tra khả năng giải bất đồng bộ (`ILevelSolver`)

```csharp
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.GameEditor;

namespace MyGame.Editor
{
    public sealed class MyLevelSolver : ILevelSolver
    {
        public string SolverName => "My Puzzle BFS";

        public UniTask<SolverResult> SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            bool solvable = TrySolve(levelJson, out int minMoves);
            string summary = solvable ? $"Solvable in {minMoves} moves." : "Unsolvable layout.";
            return UniTask.FromResult(new SolverResult(solvable, minMoves, false, summary));
        }

        private static bool TrySolve(string levelJson, out int minMoves)
        {
            minMoves = 1;
            return !string.IsNullOrWhiteSpace(levelJson);
        }
    }
}
```

### 3. Tùy chọn: Thêm tab riêng (`IGameConfigTab`) hoặc publisher (`ILevelPublisher`)

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.GameEditor;
using UnityEditor;

namespace MyGame.Editor
{
    public sealed class MyBalanceTab : IGameConfigTab
    {
        public string TabName => "My Balance";
        public int Order => 10;
        public void OnGUI() => EditorGUILayout.HelpBox("Custom game tuning tab.", MessageType.Info);
    }

    public sealed class MyS3Publisher : ILevelPublisher
    {
        public string DisplayName => "S3 Staging CDN";

        public UniTask<PublishResult> PublishAsync(PublishBundle bundle, CancellationToken ct)
        {
            return UniTask.FromResult(new PublishResult(true, "s3://my-bucket/levels"));
        }
    }
}
```

### 4. Mở cửa sổ và trỏ tới thư mục level

Mở **Window > PuzzleKit > Game Editor**, đặt **Workspace** về một thư mục tương đối tính từ `Assets/` (mặc định `Assets/Starter/Levels`), rồi bấm **Load**.

---

## Tham chiếu điểm mở rộng & API

### Contract tự động khám phá (`PuzzleKit.GameEditor`)

| Kiểu | Thành phần | Mục đích |
|---|---|---|
| `IGameLevelEditorModule` | `DisplayName`, `OnDrawLevelInspector(LevelDocument doc)`, `CreateDefaultPayloadJson()`, `ValidatePayload(string json, out string error)` | Inspector level tùy chỉnh, mẫu JSON mặc định và bộ kiểm tra payload. Khi chưa đăng ký module nào sẽ dùng trình sửa JSON thô. |
| `ILevelSolver` | `SolverName`, `SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)` | Kiểm tra khả năng giải từng level và hàng loạt (timeout mặc định: `5s` mỗi level trong `PuzzleKitGameEditorWindow`). |
| `IGameConfigTab` | `TabName`, `Order`, `OnGUI()` | Thêm các tab riêng của game sau 7 tab có sẵn, sắp xếp tăng dần theo `Order`. |
| `ILevelPublisher` | `DisplayName`, `PublishAsync(PublishBundle bundle, CancellationToken ct)` | Xuất `ManifestJson`, `RemoteConfigJson`, và `LevelFiles`. Mặc định có sẵn: `LocalFolderLevelPublisher`. |

### Kiểu dữ liệu & Runner (`PuzzleKit.GameEditor`)

| Kiểu | Thành phần | Mục đích |
|---|---|---|
| `LevelDocument` | `Descriptor` (`LevelDescriptor`), `PayloadJson`, `FilePath`, `IsDirty` | Bản ghi level trong bộ nhớ do `GameEditorWorkspace` quản lý. |
| `SolverResult` | `IsSolvable`, `MinMoves`, `TimedOut`, `Summary` | Struct kết quả hiển thị trong danh sách level dưới dạng `[OK:<minMoves>]`, `[FAIL]`, hoặc `[TIMEOUT]`. |
| `PublishBundle` | `ManifestJson`, `RemoteConfigJson`, `LevelFiles` (`IReadOnlyDictionary<string, string>`) | Payload CDN đã chuẩn hóa do `GameEditorWorkspace.BuildPublishBundle()` tạo ra. |
| `PublishResult` | `Succeeded`, `OutputLocation`, `Error` | Giá trị trả về của `ILevelPublisher.PublishAsync`. |
| `GameEditorWorkspace` | `DefaultWorkspaceAssetPath` (`"Assets/Starter/Levels"`), `WorkspaceAssetPath`, `Manifest`, `Documents`, `RemoteConfig`, `SetWorkspacePath`, `Load`, `ReloadRemoteConfig`, `SaveAll`, `AddLevel`, `DuplicateLevel`, `DeleteLevel`, `MoveLevel`, `BuildPublishBundle`, `BulkExportJson`, `BulkImportJson`, `SerializeRemoteConfigJson`, `TryApplyRemoteConfigJson`, `IsValidAssetsRelativePath`, `IsValidLevelId`, `IsPathInsideDirectory`, `IsInsidePackagesDirectory` | Đọc/ghi `levels_manifest.json`, `levels/<id>.json`, và `remote_config.json`, tự động tính lại hash SHA-256 (`LevelManifestDiffer.ComputeHash`) và `updatedUtc`. |
| `BatchSolverRunner` | `RunAsync(solver, documents, perLevelTimeout, ct, onProgress)` -> `UniTask<BatchSolverReport>` | Chạy `ILevelSolver` trên bản chụp danh sách tài liệu với timeout từng level và callback tiến độ. |
| `BatchSolverReport` | `TotalCount`, `SolvableCount`, `UnsolvableCount`, `TimedOutCount`, `ResultsByLevelId` | Báo cáo tổng hợp khi chạy solver hàng loạt. |
| `LocalFolderLevelPublisher` | `DisplayName` (`"Local Folder (CDN Bundle)"`), `PublishAsync(bundle, ct)` | Xuất atomic bằng `.tmp` + `File.Replace`/`File.Move` ra thư mục local (`levels_manifest.json`, `remote_config.json`, `levels/*.json`) kèm dọn file `.json` cũ. |

---

## Quy trình làm việc trong cửa sổ Editor

**MenuItem:** `Window/PuzzleKit/Game Editor` (`PuzzleKitGameEditorWindow.Open()`)

### Các tab có sẵn

1. **Levels** — Thanh công cụ workspace (`Load`, `Save All`, chọn module, `Bulk Export`, `Bulk Import`, chọn publisher, `Publish CDN Bundle`), danh sách bên trái (`Add`, `Dup`, `Del`, `Up`, `Dn`), inspector bên phải (`Level ID`, `Difficulty`, `File`, `SHA-256`, GUI của module, `Validate`, `Playtest Level`, `Check Solvable`, `Batch Solve All`).
2. **Economy & Shop** — Inspector nhúng (có nút tạo asset nhanh trong `Assets/Starter/Configs/`) cho `CurrencyConfig`, `ShopConfig`, và `InventoryConfig`.
3. **Rewards** — Inspector cho `RewardConfig`.
4. **Events & Deals** — Inspector cho `EventDealConfig`.
5. **Ads & IAP** — Inspector cho `AdsConfig` và `IapConfig`.
6. **Localization** — Inspector cho `LocalizationConfig` + `Ping CSV Asset` + xem trước 4.000 ký tự CSV.
7. **Remote Config** — Trình sửa JSON thô cho `remote_config.json` của workspace với `Reload` và `Validate & Save`.
8. **Custom Tabs** — Các bản triển khai `IGameConfigTab` được phát hiện, sắp xếp theo `Order`.

### Quy trình Playtest 1 chạm

Bấm **Playtest Level** sẽ lưu workspace, ghi ID level đang chọn vào `EditorPrefs` dưới khóa `PuzzleKitGameEditorWindow.PlaytestLevelIdPrefKey` (`"PuzzleKit.PlaytestLevelId"`), và vào Play Mode. Hãy đọc khóa này ở điểm vào boot/gameplay của game để nhảy thẳng tới level đích. Khóa này tự động bị xóa khi Unity quay về Edit Mode (`PlayModeStateChange.EnteredEditMode`).

---

## Lưu ý thường gặp & Bất biến

- **Chỉ ghi workspace trong `Assets/`:** Đường dẫn workspace (`GameEditorWorkspace.IsValidAssetsRelativePath` / `SetWorkspacePath`) tự cắt dấu gạch chéo cuối và từ chối mọi đường dẫn nằm ngoài `Assets/`, đường dẫn trỏ vào `Packages/`, các đoạn duyệt ngược `..`, hoặc đường dẫn gốc/có ổ đĩa; đường dẫn file level kiểm tra qua `IsPathInsideDirectory` cũng từ chối dấu phân cách đường dẫn ở cuối. `BulkExportJson` và `LocalFolderLevelPublisher` cũng từ chối ghi vào bên trong `Packages/`.
- **Bắt buộc constructor public không tham số:** `PuzzleKitGameEditorWindow` tìm `IGameLevelEditorModule`, `ILevelSolver`, `IGameConfigTab`, và `ILevelPublisher` qua `TypeCache.GetTypesDerivedFrom<T>()` và bỏ qua abstract class, interface, cũng như class không có constructor public không tham số.
- **Quy tắc Level ID & duy nhất không phân biệt hoa/thường:** `GameEditorWorkspace.IsValidLevelId` chỉ cho phép chữ cái ASCII, chữ số, `_`, và `-`. ID trùng và đường dẫn file đích được kiểm tra bằng `StringComparer.OrdinalIgnoreCase` trên `SaveAll()`, `BuildPublishBundle()`, và `BulkExportJson()` để tránh xung đột trên hệ thống file không phân biệt hoa/thường (Windows/macOS). Đổi tên Level ID tự động cập nhật đường dẫn file thành `levels/<id>.json` và xóa file cũ bị bỏ lại khi chạy `SaveAll()`.
- **Ngữ nghĩa `Load()` an toàn (Atomic):** Nếu `GameEditorWorkspace.Load()` thất bại giữa chừng (JSON hỏng, Level ID không hợp lệ, hoặc đường dẫn thoát ra ngoài workspace), workspace sẽ được xóa và reset sạch thay vì giữ lại một phần dữ liệu.
- **Dọn file cũ khi xuất bản:** `LocalFolderLevelPublisher` xóa mọi file `.json` trong `<output>/levels/` không có mặt trong `PublishBundle.LevelFiles` và ghi `levels_manifest.json` sau cùng để không bao giờ xuất ra manifest trỏ tới level còn thiếu.

---

## Điều hướng

- [Wiki Home](Home.md)
- Các gói liên quan: [Core](com.duktofn.puzzlekit-core.md) · [Game Feel](com.duktofn.puzzlekit-game-feel.md) · [UI Layout](com.duktofn.puzzlekit-ui-layout.md) · [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) · [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) · [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md)
