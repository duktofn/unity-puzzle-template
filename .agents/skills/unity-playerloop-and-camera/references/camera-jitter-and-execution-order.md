# Camera Jitter Decision Tree & Execution Order

Camera jitter is almost never a "math bug" — it is a **phase or frequency mismatch** between when the target's position updates and when the camera reads it.

## 1. Root Causes of Camera Jitter

1. **50Hz vs. 60/120Hz Frequency Aliasing:** `Rigidbody` moves in 50Hz `FixedUpdate` while the camera moves in 60–144Hz `Update`/`LateUpdate`. On frames with `0` fixed steps, the target stays still while the camera keeps moving; on the next frame, the target teleports ahead -> visible micro-vibrations.
2. **Same-Phase Script Execution Race (`Update` vs. `Update`):** Unity executes `Update()` across scripts in arbitrary order. If `CameraFollow.Update()` runs *before* `PlayerMovement.Update()`, the camera always reads a **1-frame stale position**.
3. **Sub-Pixel Quantization Feedback (2D Pixel Art):** Snapping the camera's `transform.position` to pixel grid boundaries and feeding that already-snapped value back into `SmoothDamp` injects quantization error on every frame.
4. **Frame-Rate Dependent `Lerp`:** `Vector3.Lerp(current, target, speed * Time.deltaTime)` is mathematically non-linear across varying frame times (at 30 FPS vs 120 FPS, damping converges at different speeds). Because `Vector3.Lerp` **clamps `t` to `[0, 1]`**, when `speed * dt > 1` on a lag spike it **snaps/teleports directly to the target** (it does **not** overshoot — only **`Vector3.LerpUnclamped`** overshoots); both remain frame-rate dependent, so use `Vector3.SmoothDamp` or `1f - Mathf.Exp(-decayRate * Time.deltaTime)`.

## 2. Three-Tier Decision Tree

### Tier 1: Physics-Driven Target (`Rigidbody` / `Rigidbody2D`)
- **Wrong "Fix":** Moving `CameraFollow` into `FixedUpdate()`. That hides the mismatch with the player **by degrading the entire game's camera smoothness to 50Hz** — the whole world now judders on 60/120/144Hz displays!
- **Correct Architecture:**
  1. Enable **`Rigidbody.interpolation = RigidbodyInterpolation.Interpolate`** (or `RigidbodyInterpolation2D.Interpolate`) on the player/tracked body. Unity automatically blends `Transform.position` between the last two physics ticks every render frame.
  2. Keep `CameraFollow` in **`LateUpdate()`** reading `target.position`.
  - *(Note: Choose `Interpolate` over `Extrapolate` for cameras — `Extrapolate` guesses ahead using `linearVelocity` and snaps back on sudden wall collisions.)*

### Tier 2: `Transform`-Driven Target (`CharacterController`, NavMesh, Custom Move)
- Move the target inside **`Update()`**.
- Track the target inside **`LateUpdate()`** — Unity's `PlayerLoop` guarantees 100% of `Update()` methods complete before any `LateUpdate()` runs.
- **Ordering Multiple `LateUpdate()` Systems:** When several camera modifiers share `LateUpdate()` (Follow -> Recoil/Shake -> Wall Occlusion -> LookAt), apply explicit attributes so order never breaks across builds or script reimports:
  ```csharp
  [DefaultExecutionOrder(100)] public class CameraFollow : MonoBehaviour { }
  [DefaultExecutionOrder(200)] public class CameraShake : MonoBehaviour { }
  [DefaultExecutionOrder(300)] public class CameraOcclusion : MonoBehaviour { }
  ```
  *(Or orchestrate all modifiers sequentially from one `CameraRigController.LateUpdate()` orchestrator — cleanest & zero attribute sprawl.)*

### Tier 3: 2D Pixel Art Sub-Pixel Shimmer
- Use URP's `PixelPerfectCamera` when appropriate, OR snap manually to `pixelsPerUnit` (`PPU`).
- **Critical Output-Only Snap Invariant:** Keep the camera's true floating-point position in a private field (`_continuousPosition`) and snap **only on assignment** to `transform.position`:
  ```csharp
  public sealed class PixelSnapCameraFollow : MonoBehaviour
  {
      [SerializeField] private Transform _target;
      [SerializeField] private float _smoothTime = 0.12f;
      [SerializeField] private float _pixelsPerUnit = 16f;

      private Vector3 _continuousPosition;
      private Vector3 _velocity;

      private void Awake() => _continuousPosition = transform.position;

      private void LateUpdate()
      {
          Vector3 desired = new Vector3(_target.position.x, _target.position.y, _continuousPosition.z);
          _continuousPosition = Vector3.SmoothDamp(
              _continuousPosition, desired, ref _velocity, _smoothTime, Mathf.Infinity, Time.deltaTime);

          // Snap ONLY on final output — never overwrite _continuousPosition with snapped values!
          float invPpu = 1f / _pixelsPerUnit;
          transform.position = new Vector3(
              Mathf.Round(_continuousPosition.x * _pixelsPerUnit) * invPpu,
              Mathf.Round(_continuousPosition.y * _pixelsPerUnit) * invPpu,
              _continuousPosition.z);
      }
  }
  ```

## 3. Frame-Rate Independent Smoothing Formulas

| Pattern | Verdict | Formula / Usage |
|---|---|---|
| `Vector3.Lerp(a, b, speed * dt)` / `LerpUnclamped` | **AVOID** | Both are frame-rate dependent; `Vector3.Lerp` clamps `t` to `[0, 1]` and **snaps/teleports to target** when `speed * dt > 1` (never overshoots), whereas **`Vector3.LerpUnclamped`** overshoots past the target |
| **`Vector3.SmoothDamp`** | **Preferred (Critically Damped Spring)** | Preserves momentum cleanly on sharp direction reversals (`ref _velocity`) |
| **Exponential Decay Lerp** | **Preferred (Stateless Damping)** | `float t = 1f - Mathf.Exp(-decayRate * Time.deltaTime);`<br>`pos = Vector3.Lerp(pos, target, t);` (typical `decayRate`: `8f–16f`) |

### Verification Checklist (Camera Jitter Triage)
1. Is the target driven by `Rigidbody`/`Rigidbody2D`? Confirm `interpolation == Interpolate` and camera is in `LateUpdate()`.
2. Are Cinemachine (`CinemachineBrain`) or custom camera scripts updating in `LateUpdate` (matching `Interpolate`) rather than `FixedUpdate`? *(Note: Cinemachine 3.x's `CinemachineBrain` defaults to `SmartUpdate`, which automatically selects `LateUpdate` vs `FixedUpdate` per target.)*
3. Are there competing `LateUpdate()` scripts (shake, bounds clamp, occlusion) without deterministic ordering?
4. Does any smoothing use `Lerp(..., speed * Time.deltaTime)` instead of `SmoothDamp` / `1f - Mathf.Exp(-decayRate * Time.deltaTime)`?
5. On 2D pixel art, is snapping isolated strictly to the final `transform.position` write?
