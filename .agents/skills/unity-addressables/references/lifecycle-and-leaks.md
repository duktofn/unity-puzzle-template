# Addressables Lifecycle, Reference Counting & Leak Diagnostics

## Two-Tier Reference Counting

1. **Tier 1 (Asset / Handle RefCount):** Each `LoadAssetAsync<T>` or `InstantiateAsync` increments the asset's RefCount by 1 (asset loads once and is shared). `Release(handle)` / `ReleaseInstance(go)` decrements by 1.
2. **Tier 2 (AssetBundle Container RefCount):** Asset handles increment their bundle's RefCount. Native RAM (`AssetBundle.Unload(true)`) is freed **only when every asset in the bundle reaches `RefCount == 0`**.

- **Why `Object.Destroy()` leaks:** `InstantiateAsync` loads the Source Asset (bundle `RefCount++`) and clones a Scene Instance. `Object.Destroy(instance)` removes the GameObject without signaling Addressables -> Source Asset & Bundle remain pinned (fatal in single-scene games or `DontDestroyOnLoad`).
- **Memory Hostage Trap:** If `ShopAtlas` (4 MB, `RefCount = 0`) shares a `Pack Together` bundle with `CoinIcon` (15 KB HUD, `RefCount = 1`), the bundle stays loaded. `Resources.UnloadUnusedAssets()` cannot free `ShopAtlas` because the active bundle holds a C++ pointer to it.
- **Rule:** Group bundles by **shared lifetime** ("loads together, unloads together"), never by type ("All UI", "All Audio").

## Scene Unload Retention & `SceneAssetScope`

- `Addressables.LoadSceneAsync(key, LoadSceneMode.Single)` auto-unloads the previous scene bundle, and tracked `InstantiateAsync` instances (`trackHandle = true`) are cleaned by Addressables' Scene Provider (unless manually `Destroy`ed or moved to `DontDestroyOnLoad`).
- **Primary Scene-Leak Culprits:**
  1. **Orphaned `LoadAssetAsync<T>` Handles (~90% of leaks):** Individual `LoadAssetAsync` calls inside a scene are **not** bound to the scene lifecycle. When `MonoBehaviour`s die on scene change without `OnDestroy()` calling `Release`, bundles stay pinned forever.
  2. **Zombie Retention:** `DontDestroyOnLoad` Singletons (e.g., `AudioManager` caching a dungeon BGM handle), static dictionaries, or global Event Buses holding scene-local asset handles pin those bundles across all future scenes.
- **Fix (`SceneAssetScope`):** Centralize scene-local loads in one scope component (or DI `LifetimeScope` — "what loads in a scene dies with the scene"):
  - Validate `AssetReference` with `assetRef != null && assetRef.RuntimeKeyIsValid()`.
  - Track every `AsyncOperationHandle`; after `await handle.Task`, check `if (_isDisposed || this == null || destroyCancellationToken.IsCancellationRequested)` and release immediately if cancelled mid-flight (prevents **Zombie Continuations**).
  - In `OnDestroy()` / `ReleaseAll()`, guard `_isDisposed`, iterate handles backwards, `if (handle.IsValid()) Addressables.Release(handle);`, then `Clear()`.
- **Manual Scene Unload:** Always use `Addressables.UnloadSceneAsync(sceneHandle)`. Never call `Addressables.Release(sceneHandle)` *instead* of `UnloadSceneAsync` (corrupts engine scene tracking -> pink shaders / black textures / render crash); only call `Release` after unload completes if `autoReleaseHandle: false` was explicitly passed.

## Hybrid Pool Pattern (High-Frequency Spawns)

Do **not** call `InstantiateAsync` / `ReleaseInstance` 20x/sec (async task GC churn + handle bookkeeping overhead):
1. Load prefab template once via `Addressables.LoadAssetAsync<GameObject>` (`RefCount = 1`) with re-entrancy guard (`_isInitializing`) and failure cleanup (`if (handle.IsValid()) Addressables.Release(handle)`).
2. Spawn/recycle via `UnityEngine.Pool.ObjectPool<GameObject>` using standard `Object.Instantiate(cachedPrefab)` / `SetActive` / `Object.Destroy`.
3. On teardown: reclaim/destroy active instances -> call `pool.Clear()` **first** -> `Addressables.Release(_prefabHandle)`.

## `Resources` vs. Raw `AssetBundle` vs. `Addressables`

- **`Resources`:** Causes startup hitch (builds full index tree before first scene), bloats build with unreferenced files, no live-ops. Acceptable only for 48h prototypes, game jams, or tiny immutable configs.
- **Raw `AssetBundle`:** Manual dependency hell, silent duplicated assets across bundles, `Unload(false)` orphan vs `Unload(true)` crash dilemma.
- **`Addressables`:** Auto-resolves dependency graphs (`catalog.bin` default in Addressables 2.0+; `catalog.json` is legacy/optional), bundle RefCount, CDN live-ops; requires **async-first architecture** (loading placeholders, preloaded audio cues, zero `WaitForCompletion()`).
- **`WaitForCompletion()` Hazards:** (1) Main Thread I/O + decompression hitch, (2) **Queue Flushing** (a 20 KB icon flushes a queued 50 MB background texture synchronously), (3) **throws exception on WebGL**.

## Diagnostic Workflow (Addressables 2.0 / Unity 6)

> **Note:** `Addressables Event Viewer` is **deprecated/removed** in Addressables 2.0 and Unity 6.

1. **Addressables Profiler Module:** `Window > Analysis > Profiler` -> `Profiler Modules` -> `Addressable Assets` (requires `com.unity.profiling.core`). Enable **Debug Build Layout** (`Addressables Groups > Tools > Preferences` / `Edit > Preferences > Addressables`) and use **`Play Mode Script: Use Existing Build`** (`Simulate Groups` was removed in Addressables 2.0 / Unity 6, leaving only `Use Asset Database`—which skips bundles—and `Use Existing Build`).
   - Capture immediately on the first frame after returning to Main Menu -> inspect green (still-loaded) gameplay bundles -> check `Loaded Assets` (`RefCount > 0`) for leak anchors.
   - Enable **`Assets not loaded`** to list `RefCount == 0` assets trapped inside loaded bundles (**Memory Hostages**) -> split them into separate Groups.
2. **Memory Profiler Snapshot Diff:** Snapshot 1 (Clean Menu) -> play level -> return to Menu -> Snapshot 2 -> Compare -> filter `Unity Objects`, sort by `Native Size` -> trace `AssetBundle`/`Texture2D` via **References** pane.
3. **Pre-Release Check:** Run `Window > Asset Management > Addressables > Analyze` -> **`Check Duplicate Bundle Dependencies`** to eliminate duplicated assets across Groups.
