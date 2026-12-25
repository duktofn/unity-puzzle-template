---
name: unity-threading-and-platform-concurrency
description: >-
  Enforce Unity 6 Main-Thread ICall boundaries, marshal worker and native SDK
  callbacks safely via Awaitable or frame-budgeted ConcurrentQueue without
  flooding UnitySynchronizationContext, keep mobile Ads/WebView/IAP SDK triggers
  on the Main Thread, bridge C# Job System via NativeQueue, and adapt
  concurrency across Native Mobile vs WebGL (Wasm Threads limits and Cooperative
  Time-Slicing). Use when fixing cross-thread UnityException or Android
  CalledFromWrongThreadException, integrating mobile SDKs, or porting to WebGL.
---

# Unity 6 Threading, Native SDK Bridges & Platform Concurrency

Unity's C++ engine APIs are **lock-free and Main-Thread-only** (asserting `CurrentThreadID == MainThreadID` at the ICall boundary for 60–120 FPS throughput), mobile OS UI/Ads SDKs enforce their own **OS UI-Thread rules**, and **WebGL is a single-threaded browser sandbox**.

## 1. Main-Thread Marshaling Decision Tree

| Workload / Source | Safe Marshaling Pattern | Trap to Avoid |
|---|---|---|
| One-off background I/O, JSON/GZip, crypto (Native Mobile/Desktop) | `await Awaitable.BackgroundThreadAsync()` -> pure C# -> `await Awaitable.MainThreadAsync()` | Touching `Transform`/UI inside `Task.Run`, calling `.ConfigureAwait(false)`, or running `Task.Run` on WebGL |
| High-frequency sockets, telemetry, or multi-packet background streams | **Producer-Consumer `ConcurrentQueue<T>`** drained in `Update()` with **`maxBatchSizePerFrame`** cap & cached `Action<T>` | Posting hundreds of continuations to **`UnitySynchronizationContext`** (`ExecuteTasks()` has **no frame budget** -> FPS freeze) or per-call `SynchronizationContext.Post` (delegate + boxing GC) |
| Parallel math/simulation via **C# Job System + Burst** | Write outputs into `NativeQueue<T>.ParallelWriter` (`com.unity.collections`) inside job; drain & `.Dispose()` on Main Thread after `jobHandle.Complete()` | Mutating managed services or firing UI events inside `IJobParallelFor` |
| **Native Mobile SDKs** (AdMob/AppLovin/ironSource, WebView, Billing/IAP) | **Invoke SDK triggers (`LoadAd`, `Show`, `Purchase`) on Main Thread**; route inbound SDK callbacks (e.g., `OnUserEarnedReward`) through a `ThreadSafeCallbackRelay` (`ConcurrentQueue<Action>`) — or `MobileAds.RaiseAdEventsOnUnityMainThread = true` for Google Mobile Ads | **NEVER wrap `LoadAd()`/`Show()` in `Task.Run()`** (JNI detachment / Android `CalledFromWrongThreadException` on device — hidden in Unity Editor mocks!) |

## 2. Platform Concurrency Routing (Mobile vs. WebGL)

| Target Platform | Heavy Computation Strategy | Fatal Trap |
|---|---|---|
| **Native Mobile (Android / iOS)** | `Awaitable.BackgroundThreadAsync()`, `Task.Run()` (cold pure-C# I/O), or **C# Job System + Burst** | Violating Main-Thread ICalls or native OS UI-thread rules (`Looper.getMainLooper()` / iOS Main Queue) |
| **WebGL (Standard / Banking WebView / Mobile Safari)** | **Cooperative Time-Slicing** (`1.5–3.0 ms/frame` + `Stopwatch` + yield via `Awaitable.NextFrameAsync()`/`Task.Yield()`) | **`Task.Run()` / `new Thread()` NEVER spawn background threads on WebGL** (even with Wasm Threads enabled!) |
| **WebGL Desktop (Controlled CDN Host Only)** | Wasm Threads (`threadsSupport = true`) **exclusively for Native C++ & Burst C# Jobs** | Missing **COOP/COEP/CORP** headers crashes `SharedArrayBuffer`; 4–8 Web Workers trigger iOS Safari WebKit OOM (1.5–2 GB cap) |

## Core Invariants

1. **Worker-Thread-Safe Unity APIs Only:** Pure stack value-type math (`Vector2/3/4`, `Quaternion`, `Color`, `Matrix4x4`), **`Unity.Mathematics.math`**, `System.Math`, `Debug.Log`, and `Unity.Collections` (`NativeArray`, `NativeSlice`) are safe off the Main Thread. **Do NOT assume all of `Mathf` is thread-safe** — several methods (`PerlinNoise`, `GammaToLinearSpace`, `LinearToGammaSpace`, `CorrelatedColorTemperatureToRGB`, `FloatToHalf`, `HalfToFloat`) are native `extern` C++ ICalls. Everything inheriting `UnityEngine.Object`, `Time`, `Input`, `Physics`, and `UI` is Main-Thread-only.
2. **Native SDK Trigger != Heavy Work:** Ad/IAP trigger calls take `< 0.1 ms` (non-blocking JNI/PInvoke dispatch); the SDK already offloads HTTP/RTB/VAST/video caching onto OS background pools. Wrapping triggers in `Task.Run` buys zero FPS and crashes real phones.
3. **Browser Timer Quantization (WebGL):** Never slice below `0.2 ms` (per MDN, `performance.now()` coarsens to **`100 µs`** without cross-origin isolation — up to **`1 ms`** on Safari / fingerprinting protection — and **`5 µs`** when `crossOriginIsolated === true`). Budget **`1.5–3.0 ms/frame`** and skip yielding after the last item (`i < items.Count - 1`).

## References (Load on Demand)

- `UnitySynchronizationContext` internals, 3 automatic-marshaling traps, Frame-Budgeted `ThreadSafePacketDispatcher<T>`, Job System `NativeQueue<T>`, Native Ads/WebView JNI rules & `ThreadSafeCallbackRelay`: [main-thread-marshaling-and-native-sdks.md](./references/main-thread-marshaling-and-native-sdks.md)
- Mobile POSIX vs WebGL Wasm internals, 3 Wasm Threads bottlenecks (COOP/COEP/CORP, WebKit OOM, zero C# Managed Threads), `TimeSlicedBatchProcessor` & NUnit tests: [mobile-vs-webgl-concurrency.md](./references/mobile-vs-webgl-concurrency.md)
