# Hidden Allocations Without `new` & Struct Discipline

## 4 Hidden Allocators Without `new`

### 1. Boxing (Value Type -> `object` / `System.Enum` / `interface`)
- Allocates `sizeof(struct) + 16 B` (64-bit object header, 8-byte aligned; **24 B minimum** boxed object size on 64-bit) on Managed Heap and copies the value.
- **Boxed Mutation Bug:** Mutating a `struct` through an `interface` parameter modifies the transient heap copy, silently leaving the caller's `struct` unchanged.
- **Fixes:**
  - Generic interface dispatch: `void Apply<T>(ref T target, in HitData hit) where T : struct, IDamageable` -> emits `constrained. callvirt` (**0 B GC**, mutates in place; note minor IL2CPP AOT code size per `T`).
  - Replace `state.HasFlag(flag)` (boxes `System.Enum`) with bitwise `(state & flag) == flag`.
  - Remove `Debug.Log($"...")` / `string.Format` from hot loops.

### 2. Lambda Closures
- Non-capturing lambda (`x => x.IsAlive`): Roslyn caches a static delegate (`0 B` after first init).
- Capturing a local variable (`x => x.Hp <= minHp`): allocates `<>c__DisplayClass` + delegate **every call**.
- Capturing `this` / instance field (`x => x.Dist <= _radius`): allocates `new Predicate<T>(this, ...)` **every call**.
- **Fix:** Replace with explicit index `for` loop in hot paths.

### 3. LINQ & Enumerator Boxing
- `.Where().OrderBy().Take().ToList()` allocates iterator classes, delegates, sort key arrays, result `List<T>`, and boxes `List<T>.Enumerator` when cast to `IEnumerable<T>`.
- **Fix:** Use index `for` loop writing into a pre-allocated buffer (clamped to `buffer.Length`) + in-place Insertion Sort for small `N` (`< 32`). Clear cached `UnityEngine.Object[]` buffers via `Array.Clear(...)` in `OnDisable()` so destroyed Managed Shells are not pinned.

### 4. Unity Native-to-Managed Property Getters
- Every read crosses C++ -> C# and allocates a fresh `string` or array:
  - `gameObject.tag == "Player"` -> use `gameObject.CompareTag("Player")` (C++ hash compare, 0 B).
  - `gameObject.name` / `collider.name` -> compare `gameObject.GetInstanceID()` (or `GetEntityId()` in Unity 6.2+, 0 B) and read `.name` only when the ID changes.
  - `Physics.OverlapSphere` / `RaycastAll` / `GetComponents<T>()` / `Input.touches` -> use `NonAlloc` / `List<T>` overload / Input System.
  - `mesh.vertices` / `mesh.triangles` -> cache or use `Mesh.MeshDataArray`; never read per frame.

## Struct Discipline (Stack Myth & Copy Traps)

- **Location depends on context, not type:** Local `struct` -> Stack; `struct` field inside a `class`/`MonoBehaviour` -> inline inside that object on Managed Heap; `MyStruct[]` -> array is on Heap, elements are **contiguous** (high L1 cache locality, 3–10x faster iteration than scattered `MyClass[]` pointers).
- **16-Byte Struct Guideline (Microsoft):** Structs `<= 16 B` (e.g., `Vector3` = 12 B) fit cleanly in CPU registers (distinct from the pragmatic 20-Byte allocation triage heuristic). Large structs (`> 32–64 B`) trigger stack `memcpy` when passed by value.
- **Defensive Copy Trap:** Passing a non-`readonly` struct with `in` causes Roslyn to emit a hidden stack copy before calling any non-`readonly` instance method or property getter (direct field reads and `readonly` struct members avoid defensive copies). **Prefer pairing `in` with `public readonly struct` (or marking read-only members `readonly`).**
- **Equality & Dictionary/HashSet Keys:** Default `ValueType.Equals` uses Reflection and boxes fields. Any `struct` compared for equality or used as a `Dictionary`/`HashSet` key **must** implement `IEquatable<T>`, override `Equals(object)` and `GetHashCode()` (`HashCode.Combine`), and define `==`/`!=` (or supply a custom `IEqualityComparer<T>`).
- **When to stay `class`:** Large mutable entities, inheritance/polymorphism, or reference semantics (8 B pointer copy beats large struct copy).
