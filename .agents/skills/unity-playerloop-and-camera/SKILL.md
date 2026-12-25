---
name: unity-playerloop-and-camera
description: >-
  Separate Unity 6 Simulation Time (FixedUpdate) from Presentation Time
  (Update/LateUpdate), prevent FixedUpdate Time Accumulator Spirals of Death,
  budget CPU frame pacing (locked 30/45 FPS vs erratic 60 FPS), implement the
  3-Tier Decoupled Loop, and eliminate camera jitter across Rigidbody,
  Transform, and 2D Pixel Art rigs. Use when debugging physics stutter, dropped
  or double inputs at 120Hz/low FPS, camera jitter, or frame pacing hitches.
---

# Unity 6 PlayerLoop, Fixed Timestep & Camera Tracking

`FixedUpdate` is **not** a background thread — it runs synchronously on the Main Thread `0..N` times per render frame via Unity's C++ `Time Accumulator`. Separate **Simulation Time** (`FixedUpdate`) from **Presentation Time** (`Update` / `LateUpdate`) so physics determinism never fights display refresh rates.

## 1. Execution Phase Routing

| Responsibility | Correct Phase | Never Put Here |
|---|---|---|
| Hardware input sampling (`GetKeyDown`, taps, look delta) | **`Update()`** (latch into `InputCommandBuffer`) | `FixedUpdate()` -> dropped inputs at 120Hz (`0` steps/frame) & double triggers on FPS drops (`2–3` steps/frame) |
| Physics forces, `Rigidbody` / `Rigidbody2D` integration, deterministic combat/lockstep | **`FixedUpdate()`** (constant `Time.fixedDeltaTime`) | `Update()` -> variable `dt` tunneling & non-deterministic trajectories |
| Visual smoothing, VFX/UI updates, visual interpolation, `Transform`-only movement | **`Update()`** | `FixedUpdate()` -> 50Hz visual judder / temporal aliasing on 60–144Hz screens |
| Follow cameras, IK look-at, world-to-screen UI tracking | **`LateUpdate()`** (guaranteed after 100% of `Update()`) | `Update()` (1-frame race) or `FixedUpdate()` (locks camera to 50Hz stutter) |

## 2. Camera Jitter 3-Tier Decision Tree

1. **Tier 1 — Physics-Driven Target (`Rigidbody` / `Rigidbody2D`):** Keep follow camera in **`LateUpdate()`** AND set **`Rigidbody.interpolation = RigidbodyInterpolation.Interpolate`** (or `RigidbodyInterpolation2D.Interpolate`). Never move the camera into `FixedUpdate()`.
2. **Tier 2 — `Transform`-Driven Target (`CharacterController` / custom move):** Move target in `Update()`, follow in **`LateUpdate()`**. If multiple `LateUpdate()` scripts depend on each other (e.g., follow -> screen shake -> wall occlusion), order them explicitly with `[DefaultExecutionOrder(100)]` rather than leaving Unity's arbitrary script order.
3. **Tier 3 — 2D Pixel Art Sub-Pixel Shimmer:** Use URP `PixelPerfectCamera` or snap to `PPU` (`Mathf.Round(v * ppu) / ppu`). **Output-Only Snap Rule:** Maintain a private continuous `_continuousPos` for smoothing and snap **only when assigning `transform.position`** — never feed snapped coordinates back into `SmoothDamp` (causes quantization noise/stutter).

## Core Invariants

1. **Prevent Spiral of Death on Mobile:** Default `Time.maximumDeltaTime` (`0.333s` ≈ 16 steps; caps scaled delta time) freezes mobile CPUs after any hitch. Clamp **`Time.maximumDeltaTime` to `0.10f–0.15f`** (5–7 steps max; trades brief slow-motion to save the Main Thread) and enforce **0 B/frame GC Alloc** inside `FixedUpdate()` (allocations multiply `N×` during spikes).
2. **3-Tier Decoupled Loop (Custom Kinematic / Lockstep):** (1) Sample inputs in `Update()` into a sticky latch cleared only on consume; (2) Consume & simulate in `FixedUpdate()`, saving `PreviousState` and `CurrentState`; (3) Interpolate visuals in `Update()`/`LateUpdate()` via `alpha = Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime))`.
3. **Frame-Rate Independent Smoothing:** Never write `Vector3.Lerp(a, b, speed * Time.deltaTime)`. Always use **`Vector3.SmoothDamp`** or **Exponential Decay Lerp**: `float t = 1f - Mathf.Exp(-decayRate * Time.deltaTime);`.
4. **Frame Pacing Over Peak FPS:** A rock-solid locked **30 FPS (`33.33 ms`)** or **45 FPS** beats an erratic 60 FPS with 40 ms GC/physics spikes. Treat CPU simulation budget (`16.67 ms` vs `33.33 ms`) as an upfront architectural decision, not a late GPU panic.

## References (Load on Demand)

- `Time Accumulator` internals, Spiral of Death circuit breaker, `PhysicsSafetyGuard`, 4 hazards of all-logic-in-`FixedUpdate`, 3-Tier Decoupled Loop & frame pacing budgets: [fixedupdate-accumulator-and-timestep.md](./references/fixedupdate-accumulator-and-timestep.md)
- Camera jitter 3-Tier decision tree, `Rigidbody.Interpolate` vs `Extrapolate`, `[DefaultExecutionOrder]`, 2D pixel-art output-only snapping & Exponential Decay math: [camera-jitter-and-execution-order.md](./references/camera-jitter-and-execution-order.md)
