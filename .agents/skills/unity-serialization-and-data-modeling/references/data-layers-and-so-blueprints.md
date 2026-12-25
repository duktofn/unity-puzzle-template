# Data Layers, Four Data Categories & Immutable ScriptableObject Blueprints

## 1. Four Production Data Categories

1. **Config Data (Immutable Read-Only):** Designer constants (`ScriptableObject`, JSON, CSV). Exposed via read-only interface (`IWeaponBlueprint`, `IBossCombatConfig`) — **never mutated at runtime**.
2. **Runtime Data (Session-Scoped Pure C#):** Per-instance volatile state (`WeaponRuntimeState`, `EnemyRuntimeSession`) instantiated from Config. GC-managed, zero `UnityEngine` deps, discarded fresh on match restart.
3. **Save Data (Dedicated Save DTO):** Separate persistable DTO decoupled from evolving runtime classes (see `unity-save-systems`).
4. **Shared Data (Single Writer Principle):** Global state (`WalletSystem`, Inventory) mutated exclusively through **one** validated writer (`TrySpend`, `AddGold`); all read-only consumers (HUD, Quests, Analytics) depend solely on **`IReadOnlyWallet`** (`int Gold { get; }`, `event Action<int, int> OnGoldChanged`).

## 2. Why `ScriptableObject` Must NEVER Be a Mutable Runtime Container

A `ScriptableObject` is a **disk `.asset`**, not a scene instance — 50 enemies referencing `SkeletonStatsSO` point to the **same memory address**:
1. **Play Mode Mutation Persistence (Editor):** Mutating SO fields during Play Mode **persists in Unity Editor RAM across Play runs**. While it does **not** automatically mark the `.asset` dirty on disk/Git unless `EditorUtility.SetDirty()` is called or the asset is later saved/Inspector-edited, any subsequent Inspector edit or save silently commits corrupted runtime values into version control.
2. **Editor vs. Build Divergence:** Standalone/Mobile builds pack SOs into **read-only binary archives** (runtime edits vanish on restart), while Editor retains mutations in RAM across Play runs -> QA reports *"progress lost"* while devs see *"works on my machine"*.
3. **Shared-State Corruption:** Damaging Enemy #1's `sharedStats.currentHp` simultaneously damages all 49 sibling enemies.
4. **Cloning Native Memory Trap:** Workaround `Instantiate(statsSO)` allocates unmanaged native C++ memory that C# GC does not immediately reclaim; although scene loads or `Resources.UnloadUnusedAssets()` can eventually reclaim unreferenced runtime clones, explicit `Destroy(clonedSO)` is still required for deterministic cleanup and avoiding native RAM spikes.

**Fix (Decoupled Blueprint + Pure C# State):**
- `EnemyBlueprintSO : ScriptableObject, IEnemyBlueprint` holds `[SerializeField] private` fields + public getters only.
- Each spawned `EnemyController` creates `new EnemyRuntimeSession(blueprint)` (pure C#, auto-reclaimed by GC, tested in EditMode NUnit via plain `EnemyBlueprintData : IEnemyBlueprint`).

## 3. Self-Validating Config Blueprint Pattern (`OnValidate` + `Sanitize`)

Wrap a `[Serializable]` pure C# data class (`BossCombatData : IBossCombatConfig`) inside `BossCombatConfigSO`:
- Decorate fields with `[Min(1)]`, `[Min(0.1f)]`, `[Range(0f, 1f)]`.
- Put all clamping/invariants (`maxHp = Math.Max(1, maxHp)`, `attackInterval = Math.Max(0.1f, attackInterval)` preventing `1f / 0` divide-by-zero) inside `BossCombatData.Sanitize()`.
- Call `data?.Sanitize();` inside `BossCombatConfigSO.OnValidate()` (instant Editor safety) **and** in `BossCombatData`'s constructor / JSON loader (identical safety for Remote Config & CI EditMode NUnit tests!).
- **`OnValidate()` Caveats:** `OnValidate()` is **Editor-only** (never runs in player builds — wrap any `UnityEditor` API calls in `#if UNITY_EDITOR`) and forbids direct `Destroy()` / `DestroyImmediate()` calls (defer destruction via `EditorApplication.delayCall`).

## 4. Hybrid Prefab + ScriptableObject + JSON Live-Ops Architecture

Do not force one layer to do another's job:
- **`UnitStaticConfigSO` (Layer 2):** Holds baseline `UnitStaticData`, UI `Sprite` (GUID-backed), and string `PrefabAssetGuid` / `AssetReference` — **NOT** a direct `GameObject` Prefab reference (prevents lobby Bestiary/Shop UI from pulling 3D meshes, rigs, and animations into RAM).
- **`UnitLiveBalancePatchDto` (Layer 1 — Remote JSON):** Compact over-the-air balance patch without rebuilding multi-MB Addressables bundles. **Note:** Unity's `JsonUtility` does not support `Nullable<T>` (`int?`/`float?`), so include explicit `bool hasMaxHpOverride` flags.
- **`UnitConfigResolver` (Pure C#):** Merges `IUnitEffectiveConfig` + `UnitLiveBalancePatchDto`, clamps negative/invalid values, and returns an immutable `ResolvedUnitConfig` without ever mutating the source SO.
- **`UnitPrefabViewBridge` (Layer 3 — Prefab):** Thin `MonoBehaviour` receiving `ResolvedUnitConfig` solely for presentation/animation/physics.
