# Pure Local Mode, Initial Build Size & Sliding-Window Prefetching

## 1. The Direct Reference Illusion (Why a 150 MB APK Hits 700 MB RAM)

Install size (APK/AAB) is compressed **Disk Size** (LZ4/LZMA, ASTC/ETC2). Runtime **Native RAM** expands dramatically when scenes hold direct `[SerializeField] GameObject` references:
- When a Main Menu scene with a `UIManager` referencing 20 modal prefabs (Shop, Gacha, Inventory, Codex) loads via `SceneManager.LoadScene`, Unity traverses the entire **Direct Reference Graph** and loads every prefab's textures, sprites, fonts, and audio into Native RAM on **frame zero** — before the player ever clicks a button.
- Combined with native multipliers (**2D UI Mipmaps +33%**, **Read/Write Enabled +100%**, **Audio Decompress On Load** expanding 3 MB MP3 -> 40–60 MB PCM; see `unity-memory-gc-profiling`), a 150 MB app hits 500–700 MB native RAM at title screen -> Android `lmkd` / iOS Jetsam `SIGKILL`.

### Pure Local Addressables (Zero CDN, Zero Network)
Configure Profile `Local.BuildPath` = `[UnityEngine.AddressableAssets.Addressables.BuildPath]/[BuildTarget]` (`Library/com.unity.addressables/...`, copied into `StreamingAssets/aa` during Player build) and `Local.LoadPath` = `[UnityEngine.AddressableAssets.Addressables.RuntimePath]/[BuildTarget]` (`StreamingAssets/aa` at runtime):
1. **Break Direct Reference Graph:** Replace `[SerializeField] GameObject` with `AssetReferenceGameObject` (GUID string = bytes, 0 native RAM on boot).
2. **On-Demand Stream & Evict:** Stream modal on open (`InstantiateAsync`), evict native RAM on close (`ReleaseInstance` -> `RefCount == 0`).
3. **Fast Boot & Future-Proofing:** Startup drops from seconds to milliseconds; migrating later to Remote CDN requires **changing Group schemas only** (zero gameplay code rewrite).
4. **Build Guard:** Set **`Build Addressables on Player Build`** in **`Window > Asset Management > Addressables > Settings`** (`AddressableAssetSettings` Inspector -> `Build`, or global default in **`Edit > Preferences > Addressables`**) so updated bundles always compile into player builds.

### Safe On-Demand Popup Loader Pattern (`AddressablesPopupLoader`)
- Guard spam clicks with `_isLoading` (re-entrancy flag) and check `_loadedPopupInstance != null` first.
- Await `_shopPopupReference.InstantiateAsync(transform)` with a `CancellationToken` (`destroyCancellationToken`).
- If cancelled mid-flight (or `OperationCanceledException`) after `handle.Status == Succeeded && handle.Result != null`, immediately call `_shopPopupReference.ReleaseInstance(handle.Result)`.
- Release `_loadedPopupInstance` in both `CloseAndReleasePopup()` and `OnDestroy()`.

## 2. Cutting Initial Build Size: Temporal (Lifecycle) Partitioning

**Core truth:** Addressables is **NOT** a compression algorithm. Migrating 200 MB of assets into Addressables with all groups set to `Local` yields **0% reduction** (often slightly larger due to `catalog.bin` and headers). Build size shrinks **only** by deferring *when* assets are delivered:

| Model | Initial Install | FTUE / Offline | CDN Egress Economics |
|---|---|---|---|
| **100% Local** (Traditional or All-Local Addressables) | Heavy (> 200 MB); cellular warnings hurt UA/CPI conversion | Instant, 100% offline | `$0` CDN (Store absorbs bandwidth) |
| **100% Remote** | Ultra-light (~30–40 MB) | Poor: blocking download bar before Level 1; fails offline | High: pays CDN egress for 100% of installs, including Day-1 churn |
| **Hybrid Lifecycle (Recommended)** | Balanced (~80 MB, > 60% cut) | Instant entry into **Local FTUE (Levels 1–5)**; offline safe | **Optimal:** `$0` CDN egress for early-churning users; only retained players stream Level 6+ |

### Two Traps That Sabotage Build Size Reduction
1. **Residual Direct References from Boot/Local Scenes:** Marking `Level_06` Remote while a Boot Scene manager or `LevelDatabase` SO still holds a direct `GameObject`/`Sprite` reference forces Unity's build walker to pull `Level_06` into `sharedassets0.assets` **AND** pack a duplicate in the Remote bundle. Replace all cross-boundary refs with `AssetReference` or string keys.
2. **Implicit Cross-Bundle Dependency Duplication:** A 5 MB shared VFX/frame referenced by Local `Level_01` and Remote `Level_06..20` without its own Addressable Group is cloned into every bundle (downloaded 20x). Run `Check Duplicate Bundle Dependencies` and split shared assets into **`Shared_Local`** (used by FTUE Levels 1–5) vs **`Shared_Remote`** (used exclusively by Level 6+).

## 3. Sliding-Window Background Prefetching

Avoid blocking download screens between Level 5 and Level 6 by prefetching a look-ahead window (e.g., `lookAheadWindow = 2..3`) while the player is on Level 3–4:
- **Pure C# Policy (`SlidingWindowLevelPrefetchPolicy`):** Compute candidate range `[max(currentLevel + 1, localFtueCount + 1) .. min(currentLevel + lookAheadWindow, maxLevelCount)]`, skipping already-cached levels. Unit-testable without a CDN.
- **Controller Safeguards (`AddressablesLevelPrefetchController`):**
  - Link caller `CancellationToken` with `this.destroyCancellationToken` (`CreateLinkedTokenSource`) to prevent Zombie Tasks.
  - Track `_inFlightKeys` (`HashSet<string>`) to block duplicate concurrent downloads for the same key.
  - Query `Addressables.GetDownloadSizeAsync(key)` first; if `<= 0`, mark cached and skip download.
  - Call `Addressables.DownloadDependenciesAsync(key, autoReleaseHandle: false)` and **always `Addressables.Release(handle)` inside `finally`** for both size-check and download handles.
