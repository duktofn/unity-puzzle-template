# FixedUpdate Time Accumulator, Decoupled Loop & Frame Pacing

## 1. How Unity's C++ `Time Accumulator` Works

`FixedUpdate` runs **synchronously on the Main Thread** inside the `FixedUpdate` phase of Unity's `PlayerLoop`, right before `Update`. It does **not** run on a separate thread or hardware timer.

Each render frame, the C++ engine advances an internal accumulator:

```text
// Time.maximumDeltaTime caps the SCALED delta time
clampedDt    = min(rawDeltaTime * Time.timeScale, Time.maximumDeltaTime)
accumulator += clampedDt

while (accumulator >= Time.fixedDeltaTime):
    Run FixedUpdate() + Physics.Simulate(Time.fixedDeltaTime) // when Physics.simulationMode == FixedUpdate
    accumulator -= Time.fixedDeltaTime

Run Update() -> Coroutines -> LateUpdate() -> Render
```

- **Unity 6 / 2022.2+ Physics Stepping:** Use **`Physics.simulationMode`** (`SimulationMode.FixedUpdate` vs `SimulationMode.Script` for manual `Physics.Simulate()`), which replaces deprecated `Physics.autoSimulation`.
- **Slow-Motion (`Time.timeScale` vs. `Time.fixedDeltaTime`):** Lowering `Time.timeScale` (e.g., `0.2f` bullet-time) slows `accumulator` growth, so `FixedUpdate` fires 5× less often (`10Hz` at default `0.02s`). Scale `Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale` (and restore on exit) — or enable `Rigidbody.interpolation` — to avoid choppy slow-motion physics.

### Execution Count Varies by Display Refresh Rate (`fixedDeltaTime = 0.02s` / 50Hz)
- **120 FPS (`8.33 ms/frame`):** Many frames execute **`0` `FixedUpdate` steps** (`0, 0, 1, 0, 0, 1...`).
- **60 FPS (`16.66 ms/frame`):** Alternates between `0` and `1` step (`0, 1, 1, 1, 1, 0...`).
- **Hitch / 16 FPS (`60 ms/frame`):** Executes **`3` consecutive `FixedUpdate` steps** back-to-back inside a single frame before rendering a single pixel.

## 2. The Spiral of Death & Mobile Circuit Breakers

### Failure Chain
1. A GC spike, shader compile, or 50-ragdoll collision stalls one frame to `100 ms`.
2. Next frame, the accumulator forces `100 ms / 20 ms = 5` back-to-back `FixedUpdate` + PhysX steps.
3. Heavy physics now takes `5 × 50 ms = 250 ms` on the CPU.
4. Next frame sees `250 ms`, queues `12` steps, takes `600 ms`, hits the clamp, and locks the game at **0–2 FPS** permanently until objects despawn.

### Defense Checklist
1. **Lower `Time.maximumDeltaTime` (Primary Circuit Breaker):**
   - Unity's default is **`0.3333s`** (~16 consecutive physics steps — catastrophic on mobile thermal-throttled CPUs).
   - Set **`Project Settings > Time > Maximum Allowed Timestep` to `0.10f–0.15f`** on mobile (caps at 5–7 steps). When a severe hitch occurs, Unity drops excess accumulated time (brief slow-motion) instead of freezing the Main Thread.
2. **Runtime Load Shedding (`PhysicsSafetyGuard`):** Track `_fixedStepsThisFrame` (increment in `FixedUpdate()`, reset in `Update()`). When `_fixedStepsThisFrame > 2`, shed non-essential simulation work (AI path recalcs, cloth/ragdoll polish, secondary raycasts) for the catch-up ticks.
3. **Strict Zero-Allocation Discipline:** Any `new`, LINQ, boxing, or `Physics.OverlapSphere` (non-`NonAlloc`) allocation inside `FixedUpdate()` multiplies `N×` during catch-up bursts and accelerates the Spiral of Death via Boehm GC pauses.

## 3. Four Hazards of Putting All Game Logic in `FixedUpdate`

Never treat `FixedUpdate` as a "cleaner, constant-dt replacement for `Update`":

1. **Dropped Inputs (120Hz+) & Double Triggers (FPS Drops):** One-frame edge queries (`Input.GetKeyDown`, Unity Input System `WasPressedThisFrame()`) live for **one render frame**.
   - At 120 FPS, if that render frame runs `0` `FixedUpdate` ticks, the button press is **silently dropped**.
   - During a 20 FPS hitch (`3` `FixedUpdate` ticks in one render frame), the same flag reads `true` **three times** -> double-jump, triple-fire, or corrupted cooldowns.
2. **Visual Judder / Temporal Aliasing:** Moving a non-interpolated `Transform` or camera in 50Hz `FixedUpdate` on a 120Hz/144Hz screen produces an irregular cadence (`Freeze, Freeze, Teleport, Freeze, Teleport`) that players perceive as stutter even at locked 120 FPS.
3. **Input-to-Photon Latency:** Sampling input only at 50Hz (`20 ms` buckets) adds `+15–40 ms` of sluggish response before the next render scanout.
4. **Spiral of Death Amplification:** Stuffing AI, cooldowns, timers, and UI logic into `FixedUpdate` increases per-step CPU cost, making catch-up spikes far more likely to cascade into a Spiral of Death.

## 4. The 3-Tier Decoupled Loop Pattern

For precision platformers, custom kinematic controllers, or deterministic lockstep simulations:

```csharp
// Tier 1: Input Sampling Layer (Update — 60-144Hz)
public sealed class InputCommandBuffer
{
    public float MoveX { get; private set; }
    private bool _jumpLatched;

    public void SampleFrame(float moveX, bool jumpPressedThisFrame)
    {
        MoveX = moveX;
        if (jumpPressedThisFrame) _jumpLatched = true; // Sticky latch: never overwrite with false
    }

    public bool ConsumeJump()
    {
        bool pressed = _jumpLatched;
        _jumpLatched = false; // Cleared ONLY when FixedUpdate actually consumes it
        return pressed;
    }
}
```

- **Tier 2 — Simulation Layer (`FixedUpdate()`):** Copy `CurrentState -> PreviousState`, consume `InputCommandBuffer`, advance simulation by `Time.fixedDeltaTime` (using `Rigidbody.linearVelocity` in Unity 6 or pure C# deterministic math), and write `CurrentState`.
- **Tier 3 — Presentation Layer (`Update()` / `LateUpdate()`):** Interpolate visuals smoothly between `PreviousState` and `CurrentState`:
  ```csharp
  float alpha = Mathf.Clamp01(
      (float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Time.fixedDeltaTime));
  visualRoot.position = Vector3.Lerp(prevPos, currPos, alpha);
  visualRoot.rotation = Quaternion.Slerp(prevRot, currRot, alpha);
  ```

### Interpolation vs. Extrapolation Trade-off
| Technique | Formula | Pros | Cons |
|---|---|---|---|
| **Interpolation** (Default) | `Lerp(prev, curr, alpha)` | 100% smooth, never overshoots walls or rubber-bands | Adds up to 1 fixed tick (`~20 ms` at 50Hz) of visual latency |
| **Extrapolation** | `currPos + currVel * (time - fixedTime)` | Zero visual lag | Snaps/teleports backward on sudden collisions or sharp turns |

## 5. CPU Simulation Budgets & Frame Pacing Discipline

- **Frame Budget Reality:** `60 FPS = 16.67 ms` total for OS + Main Thread simulation (AI, physics, skinning, animation, scripts) + Render Thread command submission; `30 FPS = 33.33 ms` doubles the CPU simulation headroom.
- **Steady Pacing Beats Erratic High FPS:** Human vision tolerates a locked **30 FPS (`33.3 ms` every frame)** or **45 FPS (`22.2 ms`)** far better than an uncapped 60 FPS swinging between `14 ms` and `42 ms` (GC spikes, shader compile hitches, `FixedUpdate` catch-up bursts).
- **Architectural Rule:** On simulation-heavy mobile or open-world titles, decide your target frame budget early (`Application.targetFrameRate` + matching `fixedDeltaTime` such as `1/50f` or `1/60f`), profile Main Thread CPU simulation alongside GPU time, and treat thermal headroom as part of the frame budget.
