---
name: unity-addressables
description: >-
  Architect and debug Unity Addressables across its full lifecycle: two-tier
  reference counting, scene unload leaks, Pure Local Mode for breaking Direct
  Reference RAM bloat, temporal Local+Remote build-size partitioning with
  sliding-window prefetching, and 4-Tier CDN/Hot-Update/DLC group partitioning.
  Use when RAM stays high after scene transitions, choosing Resources vs Pure Local
  vs Remote Addressables, cutting initial mobile build size, designing CDN/DLC
  update groups, or preventing WaitForCompletion() and content_state.bin failures.
---

# Unity Addressables Architecture & Delivery

Addressables is not a compression tool or a drop-in `Resources.Load` swap — it is an **async-first, reference-counted, lifecycle-partitioned asset delivery architecture**.

## 1. Adoption & Delivery Mode Decision Matrix

| Project Profile | Recommended Mode | Why |
|---|---|---|
| 1–2 scene hyper-casual / 2–4 week MVP (peak RAM < 200 MB) | **No Addressables** (`LoadSceneMode.Single` + `UnloadUnusedAssets` if additive) | Avoids async/catalog overhead when scene unloads suffice |
| ~100–150 MB mobile midcore / RPG with 10+ UI modals, skins, BGM (no CDN yet) | **Pure Local Addressables** (`StreamingAssets`, offline, `$0` CDN) | Breaks Inspector Direct Reference Graph (prevents 150 MB APK -> 650 MB boot RAM LMK crashes) and unlocks zero-code-rewrite CDN migration later |
| > 150–200 MB mobile game or Live-Ops / DLC / Hot Updates | **Hybrid Local FTUE + Remote CDN (4-Tier Partitioning)** | Keeps Core UI + initial FTUE levels local (instant launch, `$0` CDN for early churn), offloads late levels & events to CDN with sliding-window prefetch |

## 2. Non-Negotiable Lifecycle Rules

1. **Strict API Symmetry:**
   - `Addressables.LoadAssetAsync<T>` <-> `Addressables.Release(handle)`
   - `Addressables.InstantiateAsync` <-> `Addressables.ReleaseInstance(gameObject)` (**never** `Object.Destroy`!)
   - `Addressables.LoadSceneAsync` <-> `Addressables.UnloadSceneAsync(sceneHandle)` (**never** call `Addressables.Release(sceneHandle)` *instead* of `UnloadSceneAsync`; only call `Release` afterward if `autoReleaseHandle: false` was explicitly passed).
2. **Group by Lifecycle, Never Asset Type:** Native RAM (`AssetBundle.Unload(true)`) frees **only** when every asset in a bundle hits `RefCount == 0`. Mixing a 4 MB ShopAtlas with a 15 KB HUD CoinIcon creates a **Memory Hostage**.
3. **Scope Scene Loads & Guard Async:** Route scene-local `LoadAssetAsync` calls through a `SceneAssetScope` / DI `LifetimeScope` releasing all valid handles in `OnDestroy()`. Guard every post-`await` with `destroyCancellationToken` (and `_inFlightKeys` / `_isLoading` re-entrancy guards) to prevent **Zombie Continuations**.
4. **High-Frequency Spawns -> Hybrid Pool:** `LoadAssetAsync<GameObject>` once (`RefCount = 1`) + `ObjectPool<GameObject>` (`Instantiate`/`Destroy`); on teardown, `pool.Clear()` **first**, then `Addressables.Release(handle)`.
5. **Never call `WaitForCompletion()` at runtime:** Stalls Main Thread, flushes the entire C++ async loading queue synchronously, and **throws on WebGL**.
6. **Live-Ops Day-1 Invariants:** Enable **Build Remote Catalog** and **Build Addressables on Player Build**; commit **`addressables_content_state.bin`** to Git LFS / CI artifacts on every store release (losing it permanently kills differential patching); run **`Addressables Analyze -> Check Duplicate Bundle Dependencies`** before every release.
7. **Data-Only Patching Limit:** Addressables patches serialized data/assets, **NOT compiled IL2CPP C# code** (unless using HybridCLR/Lua). Never rename/change serialized field types on remote prefabs before native client updates ship.

## References (Load on Demand)

- Two-tier RefCount, `SceneAssetScope`, Hybrid Pool, `Resources`/`AssetBundle`/`Addressables`, `WaitForCompletion()`, Addressables 2.0 / Unity 6 Profiler leak tracing: [lifecycle-and-leaks.md](./references/lifecycle-and-leaks.md)
- Disk vs Native RAM illusion (150 MB -> 700 MB LMK), Pure Local Mode (`AddressablesPopupLoader`), Initial Build Size reduction (200 MB -> 80 MB FTUE + Remote), Sliding-Window Prefetching & 2 build-size traps: [delivery-and-build-size.md](./references/delivery-and-build-size.md)
- 4-Tier CDN/DLC/Hot-Update Group Partitioning, `BundledAssetGroupSchema` & `ContentUpdateGroupSchema` (`Prevent Updates`), `content_state.bin`, `ContentUpdateManager`: [group-partitioning-and-liveops.md](./references/group-partitioning-and-liveops.md)
