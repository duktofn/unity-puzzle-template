---
name: unity-serialization-and-data-modeling
description: >-
  Master Unity 6 native serialization ([SerializeField], [Serializable],
  [SerializeReference], ISerializationCallbackReceiver) and enforce clean data
  boundaries: Config vs Runtime Data vs Business Logic, Four Production Data
  Categories (with Single Writer), Prefab vs ScriptableObject vs JSON layers,
  and immutable self-validating ScriptableObject blueprints. Use when fields
  vanish from Inspector, serializing Dictionaries or polymorphism, choosing
  Prefab vs SO vs JSON, or preventing SO runtime mutation bugs.
---

# Unity 6 Serialization & Data Architecture

Unity uses a strict **native C++ serializer** (not .NET's `System.Text.Json`), and treats `Prefab`, `ScriptableObject`, and `JSON` as **three distinct architectural layers** rather than interchangeable substitutes.

## 1. Config vs. Runtime Data vs. Business Logic (3 Framing Questions)

| Layer | Guiding Question | Storage & Ownership | Anti-Pattern to Block |
|---|---|---|---|
| **Config (Blueprint)** | *"How is this entity designed?"* | Immutable `ScriptableObject`, JSON, Sheets (Game Designer) | Mutating SO in Play Mode (persists in Editor RAM across Play runs -> Editor-vs-Build divergence & silent corruption if later saved/Inspector-edited, even though not auto-dirtied on disk without `SetDirty()`) or embedding scene logic inside SO |
| **Runtime Data** | *"What is its current state?"* | Session-scoped Pure C# class/struct (GC-managed; recreated fresh on restart) | Storing mutable HP/state on shared SO (drains all 50 enemies!) or cloning `Instantiate(SO)` (unmanaged native RAM until `Destroy()` or scene unload/`UnloadUnusedAssets()`) |
| **Business Logic** | *"What rule governs the outcome?"* | Stateless Pure C# domain service/calculator (`< 5 ms` EditMode NUnit) | Duplicating combat/stat formulas inside UI tooltips or `ScriptableObject` methods |

**Grey Areas:** `AnimationCurve` keyframes & combat constants (`100` in `100/(100+Armor)`) = **Config**; `curve.Evaluate(level)` & formula math = **Business Logic**. **Shared Data** (Wallet/Inventory) obeys the **Single Writer Principle** (1 writer service + `IReadOnly*` read-only interface for consumers). **Save Data** always uses dedicated Save DTOs (`unity-save-systems`).

## 2. Prefab vs. ScriptableObject vs. JSON (3-Layer Hybrid Stack)

| Layer | Tool | Role & Trade-off |
|---|---|---|
| **Layer 1 (Outside Pipeline)** | **JSON / Binary** | Remote live-ops balance overrides, Save Game, spreadsheet exports. Blind to Unity GUIDs (string keys break silently on rename). |
| **Layer 2 (Inside Pipeline)** | **ScriptableObject** | Immutable Editor blueprints, GUID-backed asset links, Flyweight 8-byte pointer sharing, `OnValidate()`. Field *values* patch remotely via Addressables, but C# *schema* is fixed in IL2CPP. |
| **Layer 3 (Active Scene)** | **Prefab** | Visual/physical scene template (`Transform`, `Mesh`, `Animator`). Never store balance stats here (duplicates fields per `Instantiate()`, causes `.prefab` YAML Git conflicts, and pulls 3D meshes into RAM if lobby UI reads Boss Prefabs!). |

**Hybrid Live-Ops Pattern:** `UnitStaticConfigSO` holds baseline stats + lightweight UI `Sprite` + `AssetReference`/GUID (never hard 3D Prefab ref) -> merged in Pure C# (`UnitConfigResolver`) with lightweight JSON `UnitLiveBalancePatchDto` (use explicit `bool has*Override` flags for `JsonUtility`, which lacks `Nullable<T>`) -> outputs immutable `ResolvedUnitConfig` to thin `Prefab` view bridge.

## 3. Unity Native Serialization Rules (`[SerializeField]` vs `[Serializable]` vs `[SerializeReference]`)

1. **`[SerializeField]` (`UnityEngine`):** Opens private/protected **instance fields** to Unity Serializer. Rejects C# auto-properties `{ get; set; }`, `static`, `const`, `readonly`.
2. **`[Serializable]` (`System`):** Qualifies a custom class/struct layout. Serialized **inline by value** — shared RAM refs duplicate into disconnected clones on reload, subclasses suffer **polymorphism slicing**, and self-referential inline types hit Unity's **10-level recursion depth limit** (Unity 2020.1+/6; historically 7; Unity 6 ships Roslyn analyzers `UAC1005`–`UAC1008` for cycles).
3. **`[SerializeReference]`:** Serializes pure C# reference-type fields as **managed reference pointers** — preserves interfaces, abstract subclasses, polymorphism, true `null`, **cyclic graphs, and bypassing the 10-level inline depth limit** (cannot target `UnityEngine.Object` or structs; renaming/moving classes requires `[MovedFrom]`).
4. **Supported vs. Unsupported Generic/Collection Types:** Closed generic fields (`MyBox<int>`) are supported since Unity 2020.1+, while open/unbound generics, `Dictionary<K,V>`, `List<List<T>>`, and `int[,]` remain unsupported -> bridge `Dictionary` via `ISerializationCallbackReceiver` (`[SerializeField] List<TEntry>` <-> runtime `Dictionary`, overwriting duplicate Inspector keys safely; never call Unity APIs inside callbacks as they may run off the Main Thread).

## Related Skills

- Scaling 1,000+ RPG items & 500+ puzzle levels with validators & Flyweight: `unity-content-and-balance-pipelines`
- Crash-resilient save architecture, async snapshots & schema migration: `unity-save-systems`

## References (Load on Demand)

- `[SerializeField]`/`[Serializable]`/`[SerializeReference]` 4 filters, Inline Value traps, `ISerializationCallbackReceiver` Dictionary & Inspector checklist: [unity-serialization-rules.md](./references/unity-serialization-rules.md)
- Config/Runtime/Logic & 4 Data Categories, Single Writer (`IReadOnlyWallet`), why SO != runtime container, Self-Validating `Sanitize()`/`OnValidate()`, Prefab/SO/JSON Hybrid Live Patch: [data-layers-and-so-blueprints.md](./references/data-layers-and-so-blueprints.md)
