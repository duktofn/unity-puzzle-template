---
name: unity-csharp-zero-alloc
description: >-
  Audit and write allocation-safe Unity C# code: eliminate hidden GC allocations
  (boxing, closures, LINQ, native getters, delegate churn), optimize per-frame
  strings and HUD text, enforce struct discipline, and apply Hot Path vs Cold Path
  pragmatism. Use when reviewing Unity gameplay scripts, fixing Update() GC Alloc,
  choosing struct vs class, or optimizing per-frame HUD text formatting.
---

# Unity C# Zero-Alloc Discipline

Optimize allocations where they compound, not dogmatically everywhere.

## Hot Path vs. Cold Path Decision Matrix

| Path | Examples | Primary Risk | Rule |
|---|---|---|---|
| **Hot Path** | `Update`, `FixedUpdate`, `LateUpdate`, AI/combat ticks, physics callbacks, per-frame HUD | Per-frame churn -> Boehm GC spikes & fragmentation | Enforce **0 B/frame**. Use `NonAlloc` APIs, pre-allocated buffers, `readonly struct`, `for` loops, `TMP_Text.SetText` + dirty checks. |
| **Cold Path** | `Awake`, one-off UI popups, inventory sort, Editor tools | **High-Water Mark peak** from multi-MB transient spikes (e.g., naive 10 MB JSON parse -> 80 MB temp heap) | Allow readable `List<T>`, `Sort`, LINQ for few-KB churn. Aggressively eliminate multi-MB loading spikes. |

**20-Byte Rule (Pragmatic Triage Heuristic — distinct from Microsoft's official 16-byte struct guideline):** Before refactoring a small allocation, check two axes:
1. **Scale multiplier:** `20 B * 1 manager * 60 FPS = 1.2 KB/s` (tolerable) vs `20 B * 500 enemies * 60 FPS = 600 KB/s` (**must fix immediately**).
2. **Fix cost:** 1-minute safe swaps (`CompareTag`, `SetText`, cached delegate, bitwise enum) -> fix immediately. Complex 100-line manual pools/buffers for isolated cold code -> defer unless device Profiler proves a bottleneck.

## Static Code-Review Red Flags

Flag these in any Hot Path (`Update` / `FixedUpdate` / `LateUpdate` / recurring Coroutines):
- **Hidden Boxing:** `struct` passed to `interface` or `object` parameter (also causes silent **Boxed Mutation Bug**), `Enum.HasFlag(...)`, `string.Format` / `$"{a}/{b}"` (lowers to `string.Format(string, object, object)` -> up to 3 heap allocs/frame), `Debug.Log($"...")`, `struct` in `Dictionary`/`HashSet`/`EqualityComparer<T>.Default` without `IEquatable<T>`.
- **Closures, Delegates & LINQ:** `System.Linq`, `.Find(...)`, lambdas capturing locals or `this._field`, `foreach` over `IEnumerable<T>` backed by `List<T>` (boxes enumerator), frequent `+=` / `-=` on C# events inside loops (allocates immutable `MulticastDelegate` arrays).
- **Native Getters & Allocating APIs:** `gameObject.tag == "..."`, `gameObject.name`, `transform.name`, `mesh.vertices`, `mesh.triangles`, `Input.touches`, `Physics.OverlapSphere`/`RaycastAll`, `GetComponents<T>()`.
- **String & HUD Churn:** `+` / `$""` concatenation, `new StringBuilder()`, `sb.ToString()` assigned to `.text` every frame (even though `TMP_Text.text` skips mesh rebuild when equal, string formatting + boxing still allocates every frame), or `TMP_Text.SetText(...)` called **without a dirty check** (unconditionally forces TMP mesh rebuild).
- **Struct Copy Traps:** `in MyStruct` where calling non-`readonly` methods/getters on a mutable struct triggers a silent Defensive Copy; large structs (`> 32 B`) passed by value.

## Related Skills

- Event/Observer lifecycles, `ScopedEventBus<T>`, and `ObservableProperty<T>`: `unity-events-and-messaging`
- Eliminating `Update()` UI polling with Push Events / MVP: `unity-ui-architecture`
- uGUI Canvas Rebuild vs Rebatch & Sub-Canvas Partitioning: `unity-ugui-performance`

## References (Load on Demand)

- Hidden allocators, `struct` vs `class`, `readonly struct` + `in`, `where T : struct` generic dispatch, `IEquatable<T>`: [hidden-allocations-and-structs.md](./references/hidden-allocations-and-structs.md)
- Zero-alloc text & HUD (`Lookup Table`, `TMP_Text.SetText` + Dirty Check, `SetCharArray`/`ZString`): [zero-alloc-strings-and-hud.md](./references/zero-alloc-strings-and-hud.md)
