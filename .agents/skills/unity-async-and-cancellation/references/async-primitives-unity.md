# Async Primitives in Unity 6: Awaitable, UniTask, Coroutine, Task

## Comparative Matrix

| Aspect | Unity 6 `Awaitable` | UniTask | Coroutine | C# `Task` |
|---|---|---|---|---|
| **Type** | `class` (managed C# pool) | `readonly struct` | `IEnumerator` (class) | `class Task` |
| **Threading** | Native switch: `BackgroundThreadAsync()` <-> `MainThreadAsync()` | Main Thread (`PlayerLoop`) + `SwitchToThreadPool`/`SwitchToMainThread` | Main Thread only | Main (`UnitySynchronizationContext`) or `.NET ThreadPool` (unsupported on WebGL) |
| **GC Alloc** | **Near-0 B** for built-in helpers (managed C# pool; C++ owns native `PlayerLoop` hook), **but custom `async Awaitable` still boxes `IAsyncStateMachine` on suspend** | **0 B steady-state** (`readonly struct` + pooled generic promise) | Heap state machine + boxing + `new WaitForSeconds` | Heavy heap allocs (`Task`, builder, state machine, delegates) |
| **`PlayerLoop` & `Time.timeScale`** | Native `NextFrameAsync`, `FixedUpdateAsync`, `EndOfFrameAsync`, `WaitForSecondsAsync` *(no built-in unscaled `WaitForSecondsRealtimeAsync`)* | Deep `PlayerLoopTiming`; `ignoreTimeScale` option | Strict `PlayerLoop`; `WaitForSeconds` respects `timeScale` | **Blind** (`Task.Delay` uses OS wall-clock; ignores pause) |
| **Return & `try-catch`** | Full `Awaitable<T>` & `try-catch` | Full `UniTask<T>` & `try-catch` | No return value; no `yield` inside `try` with `catch` | Full `Task<T>` & `try-catch` |
| **Lifecycle** | Built-in `MonoBehaviour.destroyCancellationToken` *(Unity 2022.2+ / Unity 6)* | `GetCancellationTokenOnDestroy()` / `GetCancellationTokenOnDisable()` | Terminated on `SetActive(false)` / `Destroy` | Detached (manual `CancellationToken`) |

## Critical Traps & Safe Patterns

### Unity 6 `Awaitable`
- **Single-Await-Only Rule (Critical):** `Awaitable` instances are recycled into Unity's **managed C# object pool** immediately upon completion (like `.NET ValueTask`; C++ only manages the native `PlayerLoop` hook). Awaiting the same `Awaitable` instance twice or concurrently causes **Undefined Behavior**, pool corruption, and race conditions.
- **Allocation Reality (Custom `async Awaitable` vs. `UniTask`):** Built-in helpers (`NextFrameAsync`, `WaitForSecondsAsync`) are near-zero alloc because they reuse pooled `Awaitable` instances directly, **but custom `async Awaitable` methods still allocate/box their compiler-generated `IAsyncStateMachine` on the managed heap whenever they suspend** (unlike `UniTask`, which combines a `readonly struct` with a pooled generic promise for true 0 B steady-state).
- **Native Thread Switching (Mobile / Desktop only — not WebGL):**
  ```csharp
  await Awaitable.BackgroundThreadAsync();
  // Heavy pure-C# computation (ZERO UnityEngine APIs)
  await Awaitable.MainThreadAsync();
  if (destroyCancellationToken.IsCancellationRequested) return;
  // Safe UnityEngine API application
  ```
- **Respecting `Time.timeScale` & Missing Unscaled Helper:** `Awaitable.WaitForSecondsAsync(seconds, ct)` advances with scaled game time (pauses when `Time.timeScale == 0`). `Awaitable` has **no built-in unscaled `WaitForSecondsRealtimeAsync`** — for real-time delays (e.g., pause-menu animations), loop `await Awaitable.NextFrameAsync(ct)` accumulating `Time.unscaledDeltaTime`, or use `UniTask.Delay(..., ignoreTimeScale: true)`.

### UniTask
- Use `await UniTask.Yield(PlayerLoopTiming.FixedUpdate, ct);` and `await UniTask.Delay(ms, ignoreTimeScale: false, cancellationToken: ct);`.
- For pooled objects (where `OnDestroy` never runs on release), bind to `this.GetCancellationTokenOnDisable()` or a manually reset `CancellationTokenSource` in `OnDisable()`.
- For high-count scene-unload cancellations, avoid exception unwinding overhead with:
  ```csharp
  bool isCanceled = await UniTask.Delay(1000, cancellationToken: ct).SuppressCancellationThrow();
  if (isCanceled) return;
  ```

### Coroutine
- **Alloc trap:** `yield return new WaitForSeconds(0.5f)` inside a `while` loop allocates every iteration -> cache `WaitForSeconds` outside the loop.
- **Termination trap:** `gameObject.SetActive(false)` permanently kills the coroutine without resuming on `SetActive(true)` -> clean up flags/colliders in `OnDisable()`.
- **No error boundary:** You cannot `yield return` inside a `try` block with a `catch` clause; errors inside nested coroutines silently stall callers waiting on them.

### C# `Task`
- **Thread-safety crash:** Touching `Transform`, `GameObject`, `Physics`, `Instantiate`, or UI after `Task.Run()` / `ConfigureAwait(false)` throws `UnityException: ... can only be called from the main thread`.
- **Pause bug:** `Task.Delay` keeps ticking when `Time.timeScale == 0` (corrupts combat cooldowns and tutorial timers when the player pauses).
- **Zombie Tasks:** `async Task` keeps executing after `Destroy(gameObject)` or scene unload -> `MissingReferenceException` + pinned scene objects.

## Deterministic Testing Pattern (`ITimeProvider`)

Decouple Unity `Time` behind an `ITimeProvider` (`float DeltaTime { get; }`, `float TimeScale { get; }`) with a fake test provider to test async cooldowns/timers instantaneously in EditMode NUnit:
1. `duration <= 0` completes immediately (`RemainingTime == 0`).
2. `TimeScale == 1.0f` ticks down accurately to completion.
3. `TimeScale == 0.0f` keeps `RemainingTime` frozen across yields until cancelled.
4. Mid-flight `cts.Cancel()` catches `OperationCanceledException`, transitions cleanly to `Canceled`, and leaves `RemainingTime > 0`.
