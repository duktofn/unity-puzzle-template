# Cancellation Architecture, Zombie Tasks & Exception Triage

## 1. Dual-Memory Anatomy of a Zombie Task

Every `UnityEngine.Object` (`MonoBehaviour`, `GameObject`, `Component`) spans two heaps:
- **Native C++ Object** (unmanaged engine memory holding Transform, Mesh, native handles).
- **Managed C# Shell** (small Boehm GC object holding `IntPtr m_CachedPtr` pointing to C++).

When `Destroy(gameObject)` or `SceneManager.LoadScene()` runs:
1. Unity frees the **Native C++ Object** and zeroes `m_CachedPtr = IntPtr.Zero`.
2. Any in-flight `async` method's compiler-generated **`IAsyncStateMachine` struct has been boxed onto the Managed Heap** and registered as a continuation on a timer, HTTP socket, or `SynchronizationContext`.
3. That boxed state machine holds a strong `this` reference to the dead `MonoBehaviour` Managed Shell -> **GC cannot collect the shell or any closures/arrays/textures/audio referenced by it** until the remote I/O finishes (minutes later or never -> cross-scene RAM leaks).
4. When the `await` finally resumes, the Zombie Task runs on the dead component -> throws `MissingReferenceException`, or worse, silently writes to surviving global singletons / wallets / static events from a dead scene!

## 2. Lifecycle Token Binding Matrix

| Lifecycle Scope | Unity 6 Native Token | UniTask Equivalent |
|---|---|---|
| Component destroyed / Scene unloaded | `this.destroyCancellationToken` *(Unity 2022.2+ / built-in in Unity 6)* | `this.GetCancellationTokenOnDestroy()` |
| Pooled `MonoBehaviour` deactivated (`SetActive(false)`) | Manual `_disableCts` created in `OnEnable()`, canceled + disposed in `OnDisable()` | `this.GetCancellationTokenOnDisable()` |
| Pure C# Service / MVP Presenter (`IDisposable`) | Owned `CancellationTokenSource _cts`, canceled + disposed in `Dispose()` | Same (`_cts.Cancel(); _cts.Dispose();`) |
| Global App Shutdown | `Application.exitCancellationToken` | Same |

> **Pooled Object Rule:** `destroyCancellationToken` does **NOT** fire when a pooled object is returned via `SetActive(false)`. Always cancel pooled async work in `OnDisable()`.

## 3. Linked Timeout CTS & Memory Leak Prevention

Combining an external lifecycle token with a per-request timeout requires `CreateLinkedTokenSource`. **Failing to dispose it leaks delegates inside the parent `CancellationToken`'s internal callback list for the entire lifetime of the scene or app.**

```csharp
public enum AsyncOutcome : byte { Success, Canceled, TimedOut, Failed }

public readonly struct AsyncOperationResult<T>
{
    public readonly AsyncOutcome Outcome;
    public readonly T Value;
    public readonly Exception Error;

    private AsyncOperationResult(AsyncOutcome outcome, T value, Exception error)
    {
        Outcome = outcome;
        Value = value;
        Error = error;
    }

    public static AsyncOperationResult<T> Ok(T value) => new(AsyncOutcome.Success, value, null);
    public static AsyncOperationResult<T> Canceled() => new(AsyncOutcome.Canceled, default, null);
    public static AsyncOperationResult<T> TimedOut() => new(AsyncOutcome.TimedOut, default, null);
    public static AsyncOperationResult<T> Fail(Exception ex) => new(AsyncOutcome.Failed, default, ex);
}

public static class AsyncOperationRunner
{
    public static async Awaitable<AsyncOperationResult<T>> RunWithTimeoutAsync<T>(
        Func<CancellationToken, Awaitable<T>> operation,
        TimeSpan timeout,
        CancellationToken externalToken)
    {
        // Both CTS instances MUST be disposed via 'using' to unregister callbacks from externalToken!
        // WARNING (Native only): new CancellationTokenSource(timeout) / CancelAfter() uses System.Threading.Timer and NEVER fires on WebGL!
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            externalToken, timeoutCts.Token);

        try
        {
            T result = await operation(linkedCts.Token);
            return AsyncOperationResult<T>.Ok(result);
        }
        catch (OperationCanceledException)
        {
            // Explicit triage: NEVER route expected cancellations to Crashlytics/Sentry!
            if (externalToken.IsCancellationRequested)
                return AsyncOperationResult<T>.Canceled();

            if (timeoutCts.IsCancellationRequested)
                return AsyncOperationResult<T>.TimedOut();

            return AsyncOperationResult<T>.Canceled();
        }
        catch (Exception ex)
        {
            // Genuine unexpected failure -> log to telemetry & show retry UI
            return AsyncOperationResult<T>.Fail(ex);
        }
    }
}
```

> **Critical WebGL Timeout Warning:** `new CancellationTokenSource(timeout)` and `cts.CancelAfter(...)` rely on `System.Threading.Timer` (background timer thread) and **never fire on single-threaded WebGL**. For WebGL targets, create a plain `new CancellationTokenSource()` and drive cancellation from a `PlayerLoop` timer instead (e.g., `Awaitable.WaitForSecondsAsync` or `UniTask.Delay` calling `timeoutCts.Cancel()`).

## 4. In-Flight Resource Cleanup on Cancellation

Canceling a token only stops C# control flow; **unmanaged OS/engine handles stay leaked unless explicitly released**:
1. **File I/O (`FileStream` / `StreamWriter`):** Always wrap in `using` / `await using` so cancellation closes OS file descriptors immediately (otherwise subsequent saves throw `IOException: Sharing violation`).
2. **HTTP (`UnityWebRequest`):** Wrap in `using var req = ...` and register `using var reg = ct.Register(req.Abort);` so the native socket aborts immediately instead of burning mobile radio battery in the background.
3. **Addressables (`AsyncOperationHandle<T>`):** Remember that Addressables `LoadAssetAsync` cannot be mid-flight aborted via a token, so check cancellation right after `await` and release immediately *(on **WebGL**, prefer `Awaitable.FromAsyncOperation`, `handle.Completed` callbacks, or UniTask's `.ToUniTask()` over `handle.Task`)*:
   ```csharp
   var handle = Addressables.LoadAssetAsync<GameObject>(key);
   try
   {
       GameObject prefab = await handle.Task;
       if (ct.IsCancellationRequested)
       {
           Addressables.Release(handle);
           return null;
       }
       return prefab;
   }
   catch
   {
       if (handle.IsValid()) Addressables.Release(handle);
       throw;
   }
   ```
4. **Re-Entrancy Guards on UI Buttons:** Pair cancellation with an `_isLoading` / `_inFlight` guard (or cancel the previous request's `_requestCts` before starting the next) so double-tapping a "Claim Reward" or "Open Shop" button never launches overlapping async chains.
