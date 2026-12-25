---
name: unity-object-pooling
description: >-
  Choose and implement Unity 6 object lifecycle strategies (ObjectPool,
  SingleInstanceCache, AddressableAsync, DirectTransient), understand
  Instantiate/Destroy dual-memory CPU costs, cap Pool Bloat, and eliminate
  stale-state reuse bugs. Use when building or debugging spawners, UnityEngine.Pool
  caches, Instantiate hitches, pooled object stale state, or Fake Null leaks.
---

# Unity 6 Object Pooling & Instance Lifecycle

Pool selectively — idle pooled `GameObject`s lock Native C++ memory (Transforms, Meshes, Textures, PhysX BVH) and shift 100% of state reset onto code.

## Lifecycle Strategy Decision Tree

| Strategy | When to Use | Examples |
|---|---|---|
| **Multi-Instance Pool** (`UnityEngine.Pool.ObjectPool<T>`) | **ALL 3 hold:** high spawn rate (`>= 30/min`), short lifespan (`<= 10 s`), cheap/clean state reset | Projectiles, sparks, shell casings, damage popups, swarm enemies |
| **Single-Instance Cache** | Low frequency + heavy footprint (`> 1 MB`) | Heavy Shop UI (lazy create 1 instance, toggle via Root Canvas / `SetActive`) |
| **Addressable Async** | Heavy unique entities (`>= 10 MB`) | Stage Boss, cutscene rigs, level chunks (load async, `Addressables.Release` after segment) |
| **Direct `Instantiate` / `Destroy`** | Low frequency + light footprint (`<= 1 MB`) or complex nested state | Rare chest, Settings/Leaderboard/Tutorial popups, branching NPCs |

## Core Invariants (Check Every Pool)

1. **Bound Peak Memory (Prevent Pool Bloat):** Always set `maxSize` + an explicit overflow policy (Overflow Destroy, FIFO Stealing, or Spawn Dropping), `collectionCheck: true` for Editor/test safety (note: `ObjectPool<T>`'s `collectionCheck` runs **only in the Unity Editor** and is stripped from all Player builds, including Development Builds), time-sliced auto-trim (1–2/frame after burst cooldown) for cosmetics, and `Application.lowMemory` idle flush.
2. **4-Step Stale State Hygiene:**
   - `Awake()` / `Start()` cache **immutable refs only**; `OnEnable()` / `ResetState()` reset **all mutable fields**.
   - Strict symmetry: every `+=` in `OnEnable()` pairs with `-=` in `OnDisable()` (`OnDestroy()` never runs on pooled reuse).
   - Reset residual Native C++ state (`Rigidbody.linearVelocity`/`angularVelocity`, `TrailRenderer.Clear()`, `ParticleSystem.Clear(true)`, targeted `Animator` state/param reset or `Rebind()` if needed, `Renderer.SetPropertyBlock(null)`).
   - Store running `Coroutine` handles and stop + restore safe flags/colliders in `OnDisable()` (`SetActive(false)` permanently kills Coroutines).
3. **Avoid `Instantiate` Spikes Without Pooling:** Save prefabs inactive (`activeSelf == false`) to defer `Awake()`/`OnEnable()`, or use `Object.InstantiateAsync()` in Unity 6 (offloads cloning/deserialization, though scene integration and `Awake()` still run on the Main Thread). For high-frequency Addressable prefabs, use the Hybrid Pool pattern (`unity-addressables`).

## Related Skills

- Unity 6 `Awaitable`, cancellation & pooled `OnDisable` async teardown: `unity-async-and-cancellation`
- Main-Thread marshaling, Job System & WebGL Time-Slicing: `unity-threading-and-platform-concurrency`
- Hybrid Pool with Addressables (`LoadAssetAsync` + `ObjectPool`): `unity-addressables`

## References (Load on Demand)

- `Instantiate`/`Destroy` dual-memory cost, Fake Null leaks, Pool Bloat strategies, 4-step Stale State checklist & verification tests: [object-pooling-and-lifecycle.md](./references/object-pooling-and-lifecycle.md)
