# Instantiate/Destroy Cost, Pool Bloat & Stale State Checklist

## `Instantiate` & `Destroy` Mechanics (Dual Memory)

Every `UnityEngine.Object` splits into a **Native C++ Object** (Transform matrices, Scene Graph, PhysX BVH, render state) and a C# **Managed Shell** (`IntPtr m_CachedPtr` + script fields).

- **Why `Instantiate` spikes CPU (8–15 ms):** GC Alloc (1–2 KB Managed Shell) is `< 5%` of the cost. **`> 95%`** is 4 synchronous Main Thread C++ phases: (1) Prefab deserialization & internal/external reference fixup (deep 5–7 level hierarchies scale poorly), (2) Native C++ block allocations, (3) Scene Graph matrix dirtying + PhysX BVH broadphase insertion + Renderer registration, (4) synchronous `Awake()`/`OnEnable()` thunks.
- **GPU Upload Myth:** `Instantiate` does **not** upload shared Meshes/Textures/AudioClips to VRAM. Perceived GPU hitches are first-time **Shader Variant Compilation** or `renderer.material` cloning.
- **Mitigations without pooling:** Save prefab inactive (`activeSelf == false`) to defer `Awake()`/`OnEnable()` across frames, or use `Object.InstantiateAsync()` in Unity 6 (offloads deserialization, but scene integration and `Awake()` still run on the Main Thread).
- **`Destroy` & "Fake Null" Leak:** `Destroy(obj)` defers native destruction to end of frame (`OnDisable` -> `OnDestroy` -> unlink -> `m_CachedPtr = 0`). Overloaded `obj == null` returns `true`, while `object.ReferenceEquals(obj, null)` is still `false`. Any surviving C# reference (`List`, Singleton, static event) pins the **Leaked Managed Shell** and its C# data forever.

## Solving Pool Bloat (Peak Memory Retention)

Unbounded pools grow during combat bursts (e.g., 1,000 bullets) and pin idle Native C++ memory (Transforms, Meshes, PhysX BVH) for the rest of the level -> mobile RSS spike -> Jetsam/LMK `SIGKILL`. Destroying hundreds of idle objects in 1 frame causes a 100–250 ms Main Thread spike.

### Built-In `ObjectPool<T>` API vs. Custom Wrapper Patterns
- **Built-in `UnityEngine.Pool.ObjectPool<T>` members:** `Get()`, `Release(T)`, `Clear()`, `CountInactive`, `CountActive`, `CountAll`, `maxSize` (overflow destroy on `Release`), and `collectionCheck` (**Editor-only**).
- **Custom pool wrapper patterns** (built on top of or alongside `ObjectPool<T>`): FIFO active-list stealing, `TrimIdle(n)` time-sliced trimming, and `FlushAllIdle()` registry flush.

### 4 Bounded Pool Strategies
1. **Hard Cap (`maxSize`) + Overflow Policy:**
   - *Overflow Destroy (built-in):* Allow burst spawns, but on `Release()` when `CountInactive >= maxSize`, `ObjectPool<T>` invokes `actionOnDestroy`.
   - *FIFO Stealing (custom wrapper):* Fixed cap for decals/shells/blood; when exhausted at `maxSize`, steal oldest active item (`_activeList[0]`), reset state, and reuse (flat RAM, 0 alloc, 0 destroy).
   - *Spawn Dropping (custom wrapper):* Drop non-critical cosmetic spawns when `CountActive` exceeds threshold.
2. **Time-Sliced Auto-Trimming (custom wrapper `TrimIdle(n)`):** After idle cooldown (15–20 s post-burst) while `CountInactive > defaultCapacity`, destroy only 1–2 idle objects per frame.
3. **Priority Pooling:** Keep gameplay-critical pools (player projectiles, core enemies) pre-warmed and exempt from auto-trim; apply strict caps + FIFO stealing + aggressive auto-trim to cosmetic/audio pools.
4. **`Application.lowMemory` Emergency Flush:** Subscribe to call `Clear()` across auxiliary idle pools via a custom registry helper (`FlushAllIdle()`) + `Resources.UnloadUnusedAssets()`.

## 4-Step Stale State Diagnostic Checklist (Order of Suspicion)

1. **`Awake()` / `Start()` Confusion:** `Awake()` and `Start()` run **once** on instantiation, never on pool reuse.
   - *Fix:* `Awake()` caches **immutable references** (`GetComponent`, child refs) only. `OnEnable()` / `OnSpawn()` resets **all mutable gameplay state** (`_hp`, `_isDead`, `_cooldown`).
2. **Unpaired `OnEnable()` / `OnDisable()`:** `OnDestroy()` never runs on pooled objects. Subscribing `+=` in `OnEnable()` and `-=` in `OnDestroy()` stacks duplicate handlers (2x–3x damage/callbacks).
   - *Fix:* Strict symmetry — every `+=` in `OnEnable()` has a matching `-=` in `OnDisable()`.
3. **Residual Native C++ Component State** (`SetActive(false)` does not clear C++ buffers):
   - `Rigidbody`: zero `linearVelocity` and `angularVelocity`.
   - `TrailRenderer`: call `trailRenderer.Clear()` before/on reposition (prevents screen-spanning streaks).
   - `ParticleSystem`: call `particleSystem.Clear(true)` before replaying.
   - `Animator`: prefer resetting targeted parameters + `animator.Play("Spawn", 0, 0f)` (`animator.Rebind()` re-evaluates all animated bindings and has noticeable CPU cost; reserve it for complex state graphs).
   - `Renderer`: call `renderer.SetPropertyBlock(null)` if MPB was used.
4. **Silent Coroutine Termination:** `SetActive(false)` **permanently terminates** running Coroutines (does not pause them), skipping post-`yield` cleanup (e.g., re-enabling a `Collider` or clearing `_isAttacking`).
   - *Fix:* Store the `Coroutine` handle; in `OnDisable()`, call `StopCoroutine(_routine)`, null it, and forcibly restore safe default flags/colliders.

## Pool Verification Tests
- Rent -> Initialize -> Release -> Reuse: verify mutable state reset, zeroed velocity, and single active event subscription (`0 -> 1 -> 0` across cycles).
- Double `Release()` throws `InvalidOperationException` with `collectionCheck: true` (**runs only in the Unity Editor** — automatically stripped from all Player builds including Development Builds; add explicit active-state flags if runtime guards are needed).
- Built-in overflow release beyond `maxSize` (`CountInactive >= maxSize`) invokes `actionOnDestroy`; custom wrapper patterns: FIFO steal reuses oldest active at `CountAll == maxSize`; custom `TrimIdle(n)` stops at `defaultCapacity`.
