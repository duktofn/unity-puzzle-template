# PuzzleKit Game Editor (`com.duktofn.puzzlekit-game-editor`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-game-editor.md)

Modular Unity Editor window for authoring level packs, inspecting shared Core ScriptableObject configs, running async solvability checks, 1-click playtesting, and publishing atomic CDN level bundles.

## Package Info & Installation

| Field | Value |
|---|---|
| **Package ID** | `com.duktofn.puzzlekit-game-editor` |
| **Version** | `0.3.0` |
| **Unity** | `6000.7` (`6000.7.0f1` LTS) |
| **Assembly** | `PuzzleKit.GameEditor.Editor` (Editor-only, namespace `PuzzleKit.GameEditor`) |
| **Declared Dependencies** | `com.duktofn.puzzlekit-core` (`0.3.0`) |
| **Required Peer Packages** | `com.cysharp.unitask` (`2.5.12`), plus Core's peer `jp.hadashikick.vcontainer` (`1.20.0`) |

Add to `Packages/manifest.json`:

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

## Quickstart

Create an Editor-only `.asmdef` in your game folder referencing `PuzzleKit.GameEditor.Editor`, `PuzzleKit.Core.Runtime`, `UniTask`, and your game runtime assembly. `PuzzleKitGameEditorWindow` automatically discovers all concrete classes with public parameterless constructors via Unity `TypeCache`.

### 1. Add a Custom Level Inspector (`IGameLevelEditorModule`)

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

### 2. Add an Async Solvability Checker (`ILevelSolver`)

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

### 3. Optional: Add a Custom Tab (`IGameConfigTab`) or Publisher (`ILevelPublisher`)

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

### 4. Open the Window & Point It at Your Levels Folder

Open **Window > PuzzleKit > Game Editor**, set **Workspace** to an `Assets/`-relative folder (default `Assets/Starter/Levels`), and click **Load**.

---

## Extension Points & API Reference

### Discovery Contracts (`PuzzleKit.GameEditor`)

| Type | Members | Purpose |
|---|---|---|
| `IGameLevelEditorModule` | `DisplayName`, `OnDrawLevelInspector(LevelDocument doc)`, `CreateDefaultPayloadJson()`, `ValidatePayload(string json, out string error)` | Custom level inspector, default JSON template, and payload validator. Falls back to raw JSON editor when none is registered. |
| `ILevelSolver` | `SolverName`, `SolveAsync(string levelJson, TimeSpan timeout, CancellationToken ct)` | Single-level and batch solvability verification (default timeout: `5s` per level in `PuzzleKitGameEditorWindow`). |
| `IGameConfigTab` | `TabName`, `Order`, `OnGUI()` | Appends game-specific tabs after the 7 built-in tabs, sorted ascending by `Order`. |
| `ILevelPublisher` | `DisplayName`, `PublishAsync(PublishBundle bundle, CancellationToken ct)` | Publishes `ManifestJson`, `RemoteConfigJson`, and `LevelFiles`. Built-in default: `LocalFolderLevelPublisher`. |

### Data & Runner Types (`PuzzleKit.GameEditor`)

| Type | Members | Purpose |
|---|---|---|
| `LevelDocument` | `Descriptor` (`LevelDescriptor`), `PayloadJson`, `FilePath`, `IsDirty` | In-memory level record managed by `GameEditorWorkspace`. |
| `SolverResult` | `IsSolvable`, `MinMoves`, `TimedOut`, `Summary` | Result struct rendered in the level list as `[OK:<minMoves>]`, `[FAIL]`, or `[TIMEOUT]`. |
| `PublishBundle` | `ManifestJson`, `RemoteConfigJson`, `LevelFiles` (`IReadOnlyDictionary<string, string>`) | Normalized CDN payload built by `GameEditorWorkspace.BuildPublishBundle()`. |
| `PublishResult` | `Succeeded`, `OutputLocation`, `Error` | Return value of `ILevelPublisher.PublishAsync`. |
| `GameEditorWorkspace` | `DefaultWorkspaceAssetPath` (`"Assets/Starter/Levels"`), `WorkspaceAssetPath`, `Manifest`, `Documents`, `RemoteConfig`, `SetWorkspacePath`, `Load`, `ReloadRemoteConfig`, `SaveAll`, `AddLevel`, `DuplicateLevel`, `DeleteLevel`, `MoveLevel`, `BuildPublishBundle`, `BulkExportJson`, `BulkImportJson`, `SerializeRemoteConfigJson`, `TryApplyRemoteConfigJson`, `IsValidAssetsRelativePath`, `IsValidLevelId`, `IsPathInsideDirectory`, `IsInsidePackagesDirectory` | Loads/saves `levels_manifest.json`, `levels/<id>.json`, and `remote_config.json`, recomputing SHA-256 hashes (`LevelManifestDiffer.ComputeHash`) and `updatedUtc`. |
| `BatchSolverRunner` | `RunAsync(solver, documents, perLevelTimeout, ct, onProgress)` -> `UniTask<BatchSolverReport>` | Runs `ILevelSolver` across a snapshot of documents with per-level timeouts and progress callback. |
| `BatchSolverReport` | `TotalCount`, `SolvableCount`, `UnsolvableCount`, `TimedOutCount`, `ResultsByLevelId` | Aggregated batch solver summary. |
| `LocalFolderLevelPublisher` | `DisplayName` (`"Local Folder (CDN Bundle)"`), `PublishAsync(bundle, ct)` | Atomic `.tmp` + `File.Replace`/`File.Move` export to a local folder (`levels_manifest.json`, `remote_config.json`, `levels/*.json`) with stale `.json` cleanup. |

---

## Editor Window Workflows

**MenuItem:** `Window/PuzzleKit/Game Editor` (`PuzzleKitGameEditorWindow.Open()`)

### Built-In Tabs

1. **Levels** — Workspace toolbar (`Load`, `Save All`, module selector, `Bulk Export`, `Bulk Import`, publisher selector, `Publish CDN Bundle`), left list (`Add`, `Dup`, `Del`, `Up`, `Dn`), right inspector (`Level ID`, `Difficulty`, `File`, `SHA-256`, module GUI, `Validate`, `Playtest Level`, `Check Solvable`, `Batch Solve All`).
2. **Economy & Shop** — Embedded inspectors (with 1-click asset creation under `Assets/Starter/Configs/`) for `CurrencyConfig`, `ShopConfig`, and `InventoryConfig`.
3. **Rewards** — `RewardConfig` inspector.
4. **Events & Deals** — `EventDealConfig` inspector.
5. **Ads & IAP** — `AdsConfig` and `IapConfig` inspectors.
6. **Localization** — `LocalizationConfig` inspector + `Ping CSV Asset` + 4,000-char CSV preview.
7. **Remote Config** — Raw JSON editor for workspace `remote_config.json` with `Reload` and `Validate & Save`.
8. **Custom Tabs** — Any discovered `IGameConfigTab` implementations ordered by `Order`.

### 1-Click Playtest Flow

Clicking **Playtest Level** saves the workspace, writes the selected level ID to `EditorPrefs` under `PuzzleKitGameEditorWindow.PlaytestLevelIdPrefKey` (`"PuzzleKit.PlaytestLevelId"`), and enters Play Mode. Read that key in your game's boot/gameplay entry point to jump straight into the target level. The key is automatically deleted when Unity returns to Edit Mode (`PlayModeStateChange.EnteredEditMode`).

---

## Common Pitfalls & Invariants

- **Strict `Assets/`-Only Workspace Writes:** Workspace paths (`GameEditorWorkspace.IsValidAssetsRelativePath` / `SetWorkspacePath`) trim trailing slashes and reject any path outside `Assets/`, any path targeting `Packages/`, `..` traversal segments, or drive/rooted relative paths; level file paths validated via `IsPathInsideDirectory` also reject trailing path separators. `BulkExportJson` and `LocalFolderLevelPublisher` also refuse to write inside `Packages/`.
- **Public Parameterless Constructors Required:** `PuzzleKitGameEditorWindow` discovers `IGameLevelEditorModule`, `ILevelSolver`, `IGameConfigTab`, and `ILevelPublisher` via `TypeCache.GetTypesDerivedFrom<T>()` and skips abstract types, interfaces, and types without a public parameterless constructor.
- **Level ID & Case-Insensitive Uniqueness:** `GameEditorWorkspace.IsValidLevelId` allows only ASCII letters, digits, `_`, and `-`. Duplicate IDs and target file paths are checked with `StringComparer.OrdinalIgnoreCase` across `SaveAll()`, `BuildPublishBundle()`, and `BulkExportJson()` to prevent collisions on case-insensitive filesystems (Windows/macOS). Renaming a level ID automatically updates its file path to `levels/<id>.json` and deletes the orphaned previous file on `SaveAll()`.
- **Atomic `Load()` Semantics:** If `GameEditorWorkspace.Load()` fails partway through (corrupt JSON, invalid level ID, or path escaping the workspace), it clears and resets workspace state cleanly instead of leaving partial documents loaded.
- **Stale File Cleanup on Publish:** `LocalFolderLevelPublisher` deletes any `.json` file under `<output>/levels/` that is not present in `PublishBundle.LevelFiles` and writes `levels_manifest.json` last so partial runs never publish a manifest referencing missing levels.

---

## Navigation

- [Wiki Home](Home.md)
- Related Packages: [Core](com.duktofn.puzzlekit-core.md) · [Game Feel](com.duktofn.puzzlekit-game-feel.md) · [UI Layout](com.duktofn.puzzlekit-ui-layout.md) · [LevelPlay Adapter](com.duktofn.puzzlekit-adapter-levelplay.md) · [Unity IAP Adapter](com.duktofn.puzzlekit-adapter-unityiap.md) · [Firebase Adapter](com.duktofn.puzzlekit-adapter-firebase.md)
