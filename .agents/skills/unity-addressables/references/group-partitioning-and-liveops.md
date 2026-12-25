# 4-Tier Addressables Group Partitioning, Hot Updates & DLC

## 1. Two Critical Schemas & Build Settings

### `BundledAssetGroupSchema`
- **BuildPath / LoadPath:** `Local` (`StreamingAssets`, offline) vs `Remote` (CDN URLs).
- **Bundle Mode Trade-offs:**
  | Mode | Bundles | Patch Cost (1 Asset) | HTTP & Header RAM | Optimal Use Case |
  |---|---|---|---|---|
  | **Pack Together** | 1 per group | High (redownloads whole group) | Minimal | Core Local, Tutorial, small short-lived Events (5–15 MB) |
  | **Pack Separately** | 1 per asset | Minimal (1 asset) | High (file-handle limits, header RAM, HTTP contention) | Huge standalone assets (4K cutscenes, standalone PSB levels) |
  | **Pack Together By Label** | 1 per label combo | Low (labeled chunk) | Moderate | Chapter packs, DLC, character skin sets |
  - **Multi-Label Nuance:** An asset with two labels (`Chapter_01` + `Boss`) compiles into a **third separate hybrid bundle** unique to that label combination.
- **Compression:** Use **LZ4** (chunk-based, streaming-friendly, no Main Thread hitch) in production. Reserve **LZMA** (15–20% smaller, full-bundle decompression spike) strictly for massive initial background downloads.

### `ContentUpdateGroupSchema` (Update Restrictions)
- **`Prevent Updates` (Cannot Change Post Release):** For Local binary groups and large DLC/chapter packs. Never overwrites base archives; run **`Tools > Check for Content Update Restrictions`** (or Analyze) to extract only modified assets into a tiny remote `*_content_update` patch group. Local assets **can** be hot-patched remotely this way without an app store update!
- **`Can Change Post Release` (`Prevent Updates` disabled):** For small volatile Remote groups (Live-Ops events, rotating shops). Recompiles the full group archive in place with a new hash.

### Day-1 Live-Ops Invariant: `Build Remote Catalog` + `addressables_content_state.bin`
- Enable **Build Remote Catalog** from v1.0 (if unchecked at launch, clients never poll remote catalog endpoints).
- **Preserve `addressables_content_state.bin`** (`Assets/AddressableAssetsData/<Platform>/` or custom Content State Build Path) in **Git LFS or CI/CD release artifacts** for every shipped store build. It is the **binary release snapshot storing bundle hashes, asset GUIDs, and group mappings required for differential content updates** — discarding it forces a full `Build Player Content` rebuild, regenerating hashes and forcing players to redownload everything (or requiring a store update).

## 2. The 4-Tier Group Partitioning Architecture

| Tier | Path & Mode | `Prevent Updates` | Contents & Goal |
|---|---|---|---|
| **Tier 1: Core Local** | `Local`, `Pack Together` | **Enabled** | Boot scene, core fonts, base UI SFX, tutorial, initial FTUE levels -> instant offline launch, protects Day-1 retention |
| **Tier 2: Dynamic Live-Ops & Events** | `Remote`, `Pack Together`, 1 group per event (5–15 MB) | **Disabled** | Seasonal banners, event skins, event shop/music (2–3 week lifespan) -> clean full rebuilds isolated from core |
| **Tier 3: Level Packs & DLC** | `Remote`, `Pack Together By Label` (or 1 group/chapter) | **Enabled** | Chapters/stages beyond FTUE, 2K env textures -> background stream by progression; bugfixes extract tiny delta patches |
| **Tier 4: Shared Dependencies** | Split **`Shared_Local`** vs **`Shared_Remote`** | **Enabled** | Shared shaders, materials, sprite atlases, core HUD. **Rule:** Any asset referenced by Tier 1 MUST live in `Shared_Local` (putting it in Remote causes pink shaders offline!) |

Always run **`Window > Asset Management > Addressables > Analyze`** -> **`Check Duplicate Bundle Dependencies`** before release so shared textures/shaders are never silently cloned across bundles.

## 3. Runtime Content Update Flow (`ContentUpdateManager`)

1. **`Addressables.CheckForCatalogUpdates(autoReleaseHandle: false)`:** Poll remote CDN; verify `Status != Failed`; release handle in `finally`.
2. **`Addressables.UpdateCatalogs(autoCleanBundleCache: true, catalogs, autoReleaseHandle: false)`:** Apply new manifests and purge obsolete cached bundles; release handle in `finally`.
3. **`Addressables.GetDownloadSizeAsync(key)`:** Compute exact remaining delta bytes (skips already-cached bundles); if `<= 0`, short-circuit to 100%; release handle in `finally`.
4. **`Addressables.DownloadDependenciesAsync(key, autoReleaseHandle: false)`:** Poll `handle.GetDownloadStatus()` (`Percent`, `DownloadedBytes`, `TotalBytes`), respect `CancellationToken`, release handle in `finally`.

## 4. Hard Boundary: Data Only, Not C# Code

AssetBundles contain serialized data/prefabs only — **compiled IL2CPP C# code cannot be hot-patched via Addressables** (without HybridCLR/Lua). Never alter serialized field types or delete serialized properties on remote prefabs before the matching native binary ships, or older clients will fail deserialization.
