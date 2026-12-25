---
name: unity-async-and-cancellation
description: >-
  Select Unity 6 async primitives (Awaitable, UniTask, Coroutine, C# Task),
  eliminate Zombie Tasks on scene unload or Destroy, manage linked timeout
  CancellationTokenSource lifecycles, triage OperationCanceledException cleanly,
  and unit-test async flows deterministically with ITimeProvider. Use when
  writing async gameplay or UI flows, fixing MissingReferenceException after
  scene unload, or designing timeout and cancellation pipelines.
---

# Unity 6 Async Primitives, Cancellation & Zombie Tasks

Unity `Destroy()` tears down the Native C++ object (`m_CachedPtr = IntPtr.Zero`), **never** the C# async state machine running on the Managed Heap. Every detached `async` call without cancellation becomes a **Zombie Task** that pins scene graphs in RAM, mutates global state, and crashes with `MissingReferenceException`.

## 1. Async Primitive Decision Tree (Unity 6)

| Primitive | Use When | Avoid When |
|---|---|---|
| **Unity 6 `Awaitable`** | **Default** for Unity 6 projects needing near-zero-alloc built-in `PlayerLoop` awaits + native Main/Background thread switching | Same handle awaited twice (**single-await-only**), custom `async Awaitable` hot loops (boxes `IAsyncStateMachine` on suspend), or rich stream combinators |
| **UniTask** | Projects already adopting UniTask or needing rich `PlayerLoopTiming`, `WhenAll`/`WhenAny`, or zero-alloc `.SuppressCancellationThrow()` | Strict zero third-party dependency requirement |
| **Coroutine** | Tiny 3-line UI fade or throwaway prototype | Return values, `try-catch`, branching flows, or hot loops (`new WaitForSeconds` allocs) |
| **C# `Task`** | Pure C# domain/transport libraries or cold native background I/O off Unity APIs | **NEVER** inside 60 FPS gameplay loops (`Time.timeScale` blind, heavy GC) or **`Task.Run()` on WebGL** |

## 2. Cancellation & Exception Triage Rules

1. **Propagate Lifecycle Tokens Everywhere:** Pass **`MonoBehaviour.destroyCancellationToken`** (Unity 2022.2+, built-in in Unity 6; or UniTask's `GetCancellationTokenOnDestroy()` / `GetCancellationTokenOnDisable()` for pooled objects) down every async chain and guard post-`await` Unity accesses.
2. **Always `using`-Dispose Linked Timeout CTS:** When combining lifecycle + timeout via `CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token)`, **always wrap both in `using`** (or `finally { Dispose(); }`). Undisposed linked CTS instances permanently leak callback delegates inside the parent token's registration list. *(WebGL: `new CancellationTokenSource(timeout)` / `CancelAfter()` never fires — drive timeouts via a `PlayerLoop` timer.)*
3. **Triage `OperationCanceledException` BEFORE `Exception`:** Catch `OperationCanceledException` explicitly before generic `catch (Exception ex)` so user back-button exits and scene unloads never spam Crashlytics/Sentry with false errors. Disambiguate **Caller Canceled** (`externalToken.IsCancellationRequested`) vs **Timed Out** (`timeoutCts.IsCancellationRequested`).
4. **Avoid Scene-Unload Exception GC Spikes (UniTask):** When unloading scenes with dozens of active animations/timers, use `bool canceled = await UniTask.Delay(..., ct).SuppressCancellationThrow();` to return a `bool` with **0 B GC** instead of throwing/unwinding dozens of `OperationCanceledException` stacks.
5. **Release Native/OS Handles in `finally` / `using`:** On cancellation, explicitly close `FileStream` (`using`), abort `UnityWebRequest`, and release valid Addressables handles (`if (handle.IsValid()) Addressables.Release(handle)`).

## Core Invariants

1. **Single-Await-Only (`Awaitable`):** Never `await` the same Unity 6 `Awaitable` instance twice or concurrently (engine pools & recycles it immediately -> undefined behavior).
2. **No `async void` Outside Thin UI Entrypoints:** If a Unity button callback must be `async void`, wrap its entire body in `try / catch (OperationCanceledException) / catch (Exception)` so unobserved exceptions never silently crash or vanish.
3. **Deterministic Testing:** Abstract `Time` behind `ITimeProvider` so async timers, pause (`timeScale == 0`), timeout, and mid-flight cancellation run instantaneously in EditMode NUnit.

## Related Skills

- Main-Thread marshaling (`UnitySynchronizationContext`, `ConcurrentQueue<T>`), Native Mobile Ads/SDKs, Job System, and Mobile vs WebGL concurrency: `unity-threading-and-platform-concurrency`
- `FixedUpdate` accumulator, `Update` vs `LateUpdate`, and frame pacing: `unity-playerloop-and-camera`

## References (Load on Demand)

- `Awaitable` vs `UniTask` vs `Coroutine` vs `Task` matrix, traps & `ITimeProvider` tests: [async-primitives-unity.md](./references/async-primitives-unity.md)
- Dual-memory Zombie Task anatomy, Linked Timeout CTS leak prevention, `AsyncOperationRunner<T>` exception triage & resource cleanup: [cancellation-and-zombie-tasks.md](./references/cancellation-and-zombie-tasks.md)
