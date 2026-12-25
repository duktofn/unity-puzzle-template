# Main-Thread Marshaling, UnitySynchronizationContext & Native Mobile SDKs

## 1. Why Unity APIs Are Main-Thread-Only

Unity's C++ core avoids mutexes on Transforms, GameObjects, Meshes, uGUI, and Scene Graph mutations so the 60–120 FPS `PlayerLoop` runs lock-free without lock contention or deadlocks. At the C#-to-C++ ICall boundary, Unity checks `CurrentThreadID == MainThreadID` and throws `UnityException: ... can only be called from the main thread` on any mismatch.

### Safe vs. Unsafe on Worker Threads
- **Safe on Worker Threads:** Pure C# data structures & I/O, **`Unity.Mathematics.math`**, `System.Math`, Unity stack math value types (`Vector2/3/4`, `Quaternion`, `Color`, `Matrix4x4`, `Rect`), `Debug.Log*`, and C# Job System / `Unity.Collections` (`NativeArray`, `NativeSlice`, `NativeQueue.ParallelWriter`).
- **Not All `Mathf` Is Thread-Safe:** Several `Mathf` methods (`PerlinNoise`, `GammaToLinearSpace`, `LinearToGammaSpace`, `CorrelatedColorTemperatureToRGB`, `FloatToHalf`, `HalfToFloat`) are native `extern` C++ ICalls rather than pure C#. Prefer **`Unity.Mathematics.math`** or `System.Math` for worker-thread math.
- **Strictly Main-Thread-Only:** Any `UnityEngine.Object` (`GameObject`, `Transform`, `Component`, `Texture2D`, `Mesh`, `AudioClip`, `ScriptableObject` creation), `Time.*`, `Input.*`, `Physics.*`, `Resources`/`Addressables` orchestration, `SceneManager`, and all uGUI / UI Toolkit mutations.

## 2. `UnitySynchronizationContext` Internals & Hidden Traps

When you `await Task.Run(...)` from the Main Thread, C# captures `SynchronizationContext.Current` (`UnitySynchronizationContext`). On completion, the continuation is enqueued into Unity's internal **`m_AsyncWorkQueue`** and drained during **`Update.ScriptRunDelayedTasks`** (`ExecuteTasks()` / `Exec()`).

### Critical Warning: Unbounded Frame Draining
`UnitySynchronizationContext.ExecuteTasks()` drains **every** queued continuation in a single frame with **zero frame time budget**. If 200 network packets or background decryptions finish simultaneously, all 200 UI/scene callbacks execute back-to-back in one frame -> massive FPS hitch.

### 3 Traps That Silently Break Automatic Marshaling
1. **Touching Unity APIs *inside* the `Task.Run` lambda:** The lambda body executes on a `.NET ThreadPool` worker; only code *after* `await` returns to the Main Thread.
2. **Calling `.ConfigureAwait(false)`:** Discards `UnitySynchronizationContext` -> all subsequent lines execute on a random worker thread -> instant `UnityException` on the first UI/Transform call.
3. **Callbacks Originating on Raw Threads / Native Sockets / Plugins:** A socket `ReceiveAsync` callback or native C++/Java/Obj-C thread has `SynchronizationContext.Current == null` -> `await` inside that handler never returns to the Main Thread.

## 3. Three Marshaling Patterns

### Pattern A: `Awaitable` Thread Switch (Best for One-Off Cold I/O)
```csharp
await Awaitable.BackgroundThreadAsync();
var parsed = ParseLargePayload(rawBytes); // Pure C# only
await Awaitable.MainThreadAsync();
if (destroyCancellationToken.IsCancellationRequested) return;
ApplyToView(parsed);
```

### Pattern B: `SynchronizationContext.Post` (Avoid in Hot Paths)
Requires caching `SynchronizationContext.Current` during `Awake()` on the Main Thread and calling `mainCtx.Post(_ => ..., state)`. **Allocates a `SendOrPostCallback` delegate and boxes value-type `state` on every call** — never use for high-frequency packets or telemetry.

### Pattern C: Frame-Budgeted Producer-Consumer (`ThreadSafePacketDispatcher<T>`)
Use for high-throughput networking, WebSockets, or multi-item worker pipelines:
```csharp
using System;
using System.Collections.Concurrent;

public sealed class ThreadSafePacketDispatcher<T>
{
    private readonly ConcurrentQueue<T> _queue = new();
    private readonly int _maxBatchSizePerFrame;
    private readonly Action<T> _cachedHandler; // Cached once -> 0 B/frame delegate alloc

    public ThreadSafePacketDispatcher(Action<T> handler, int maxBatchSizePerFrame = 16)
    {
        _cachedHandler = handler ?? throw new ArgumentNullException(nameof(handler));
        _maxBatchSizePerFrame = Math.Max(1, maxBatchSizePerFrame);
    }

    // Safe to call from any background thread, socket thread, or native plugin callback
    public void Enqueue(T item) => _queue.Enqueue(item);

    // Call from MonoBehaviour.Update() on Main Thread
    public int DrainBudget()
    {
        int processed = 0;
        while (processed < _maxBatchSizePerFrame && _queue.TryDequeue(out T item))
        {
            _cachedHandler(item);
            processed++;
        }
        return processed;
    }
}
```

### C# Job System Bridge (`NativeQueue<T>`)
`NativeQueue<T>` requires the **`com.unity.collections`** package. Inside `IJob` / `IJobParallelFor`, write gameplay events/hits into a `NativeQueue<T>.ParallelWriter`. On the Main Thread after `jobHandle.Complete()`, drain the `NativeQueue<T>`, publish into managed services or UI events, and call **`.Dispose()` on the Main Thread** (e.g., on teardown or after completion for temp/persistent containers) to prevent native memory leaks.

## 4. Native Mobile SDKs (Ads, WebViews, IAP) & JNI/OS UI Boundaries

### The Illusion That Causes Production Crashes
Developers often wrap `AdsSDK.LoadAd()` or `AdsSDK.ShowRewarded()` in `Task.Run()` thinking "ads do heavy network/video work." **This conflates the Trigger Call with the Native Pipeline:**
- **Trigger Call (`< 0.1 ms`):** A lightweight non-blocking JNI (Android) or Objective-C/PInvoke (iOS) dispatch.
- **Native Background Pipeline:** AdMob / AppLovin / ironSource / Billing SDKs **already** offload RTB bidding, HTTP, VAST XML parsing, and video file caching onto native OS worker pools internally.
- **Why OS Main Thread Is Mandatory:** Ads, consent dialogs, and IAP sheets mount **Native OS Views** (`android.webkit.WebView`, `SurfaceView`, `Activity` on Android's `Looper.getMainLooper()`; `WKWebView`, `UIViewController` on iOS Main Dispatch Queue).
- **Fatal Result of `Task.Run(LoadAd)`:**
  - **Android:** Crashes with `CalledFromWrongThreadException` / `IllegalStateException`, AND worker threads created by `.NET ThreadPool` are detached from the Android JVM (`AttachCurrentThread` missing -> JNI leaks or native `SIGSEGV`).
  - **Editor Blind Spot:** Unity Editor uses C# stub/mock adapters that do not touch Android `Looper` or iOS `UIKit`, so this crash **passes 100% of Editor tests** and explodes only on real phones!

### Inbound Native SDK Callbacks (`ThreadSafeCallbackRelay`)
Native Android/iOS SDKs frequently fire completion callbacks (`OnUserEarnedReward`, `OnAdClosed`, `OnPurchaseUpdated`) from **native OS background threads or the Android OS UI thread (`Looper.getMainLooper()`)** — on Android, the OS UI thread is a **different thread** from Unity's engine Main Thread (`UnityMain`)!
- **SDK Built-In Option:** The Google Mobile Ads Unity Plugin supports `MobileAds.RaiseAdEventsOnUnityMainThread = true`, which marshals its ad events onto `UnityMain` automatically.
- **Universal Pattern:** For SDKs without built-in marshaling (or custom JNI/Obj-C plugins), always relay inbound callbacks onto `UnityMain` before touching `GameObject`, uGUI, `AudioSource`, or `Addressables`:

```csharp
public sealed class ThreadSafeCallbackRelay
{
    private readonly ConcurrentQueue<Action> _queue = new();
    private readonly int _unityMainThreadId;
    private readonly int _maxBatchSize;

    public ThreadSafeCallbackRelay(int unityMainThreadId, int maxBatchSize = 8)
    {
        _unityMainThreadId = unityMainThreadId;
        _maxBatchSize = Math.Max(1, maxBatchSize);
    }

    public void Post(Action callback)
    {
        if (callback == null) return;
        // Fast path if already on Unity Main Thread
        if (Environment.CurrentManagedThreadId == _unityMainThreadId)
        {
            callback();
            return;
        }
        _queue.Enqueue(callback);
    }

    // Call in Update() of a persistent root MonoBehaviour
    public void Pump()
    {
        int count = 0;
        while (count < _maxBatchSize && _queue.TryDequeue(out Action cb))
        {
            cb();
            count++;
        }
    }
}
```
