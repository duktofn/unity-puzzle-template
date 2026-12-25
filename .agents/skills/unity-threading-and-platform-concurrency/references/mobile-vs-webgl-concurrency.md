# Mobile vs. WebGL Concurrency & Cooperative Time-Slicing

## 1. Runtime Architecture Divergence

- **Native Mobile (Android / iOS IL2CPP ARM64):** OS kernel runs preemptive POSIX threads across physical CPU cores (big.LITTLE / DynamIQ) with direct shared heap access and hardware atomics. Pure C# math/parsing runs in true parallel via `Task.Run`, `Awaitable.BackgroundThreadAsync()`, or C# Job System; only UnityEngine APIs and native OS UI SDKs enforce Main-Thread checks.
- **WebGL (Emscripten Wasm Browser Sandbox):** Runs inside the browser's single-threaded event loop alongside DOM layout, JS input, Web Audio, and WebGL draw calls. Blocking C# for `200 ms` freezes the whole tab; blocking several seconds triggers *"Page Unresponsive"*.

## 2. Three Fatal Bottlenecks of WebGL Wasm Threads (`threadsSupport = true`)

Do **not** assume enabling `PlayerSettings.WebGL.threadsSupport = true` lets you port Mobile multithreading to WebGL:
1. **Mandatory COOP / COEP / CORP Security Headers:** Browsers block `SharedArrayBuffer` (Spectre/Meltdown mitigation) unless the server serves ALL three headers:
   - `Cross-Origin-Opener-Policy: same-origin`
   - `Cross-Origin-Embedder-Policy: require-corp` (or `credentialless`)
   - `Cross-Origin-Resource-Policy: cross-origin` (on cross-domain assets)
   - Without them, multithreaded WebGL crashes immediately on boot. Breaks third-party CDNs, payment gateways, analytics, and embedded banking/fintech WebViews/iframes where you cannot alter edge headers.
2. **Mobile Browser (iOS Safari WebKit) OOM Crashes:** Each Web Worker allocates its own runtime stack and scaffolding; pre-allocating 4–8 workers inflates initial Wasm Heap against strict 1.5–2 GB WebKit per-tab RAM quotas -> silent tab kill/reload with no stack trace.
3. **Zero Support for C# Managed Threads (Critical):** WebAssembly lacks Multithreaded GC. Even with `threadsSupport = true` and valid COOP/COEP headers, Wasm Threads **ONLY** accelerate Native C++ engine systems and **Burst-compiled C# Jobs (`IJob`, `IJobParallelFor`)**. `System.Threading.Thread`, `ThreadPool`, and `Task.Run()` **never** spawn background threads on WebGL (stripped, `PlatformNotSupportedException`, or synchronous execution).

## 3. Cooperative Time-Slicing Architecture (`TimeSlicedBatchProcessor`)

Works uniformly across Android, iOS, and WebGL with zero server header dependencies and zero UI freezes:
- **Budget Math:** Out of a `16.67 ms` (60 FPS) frame, rendering/input/physics use ~8–10 ms -> allocate **`1.5–3.0 ms/frame`** to cooperative background batches.
- **Timer Quantization Trap:** For Spectre/Meltdown defense (per MDN), browsers coarsen `performance.now()` to **`100 µs`** without cross-origin isolation (up to **`1 ms`** on Safari / fingerprinting protection) and **`5 µs`** when `crossOriginIsolated === true`. Never set budgets `< 0.2 ms`.
- **Clean Implementation Invariants:**
  1. Pure C# class (`TimeSlicedBatchProcessor<TInput, TOutput>`) decoupled from `UnityEngine`.
  2. Inject `Func<Task> yieldStrategy` (defaults to Unity 6 `Awaitable.NextFrameAsync()` or `Task.Yield()` in production; returns `Task.CompletedTask` in EditMode NUnit for instant deterministic tests).
  3. Check `cancellationToken.ThrowIfCancellationRequested()` on every item (wire to `MonoBehaviour.destroyCancellationToken` at the scene boundary).
  4. Yield **only when more items remain**: `if (i < items.Count - 1 && stopwatch.Elapsed.TotalMilliseconds >= maxMsPerFrame)` -> prevents an unnecessary 1-frame delay after the final item -> `await _yieldStrategy().ConfigureAwait(true); stopwatch.Restart();`.

## 4. Concurrency Trade-off Matrix

| Strategy | Multi-Core | WebGL Safe | Server Headers | Mobile Web OOM Risk | Best Fit |
|---|---|---|---|---|---|
| `Task.Run` / C# `Thread` | High (Native) | **No** (never background on WebGL) | None | N/A | Native Mobile/Desktop I/O & cold JSON parsing |
| C# Job System + Burst | Maximum | Only with Wasm Threads | COOP/COEP on WebGL | High on WebGL | Native physics, particles, large math arrays |
| Wasm Threads (Pthreads) | Web Workers | Desktop controlled hosts | **Mandatory COOP/COEP/CORP** | High (iOS WebKit) | Heavy desktop-only 3D WebGL portals |
| **Time-Sliced Cooperative** | Single-thread | **100% universal** | **None** | **Minimal** | Cross-platform Mobile+WebGL, WebViews, mini-games |
