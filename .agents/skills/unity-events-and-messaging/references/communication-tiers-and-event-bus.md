# Communication Tiers, MulticastDelegate Mechanics & Scoped Event Bus

## 1. `MulticastDelegate` Mechanics Under the Hood

Every C# `event Action` is backed by `System.MulticastDelegate` whose `_invocationList` holds an `object[]` of individual `Delegate` instances (each carrying its own target reference and method pointer):
- **Synchronous Main-Thread Execution:** `OnEvent?.Invoke()` runs subscribers sequentially on the Main Thread. A slow listener stalls the frame; an unhandled exception aborts all subsequent subscribers.
- **Non-Deterministic Order in Unity:** Execution follows `+=` order, which depends on non-deterministic scene `Awake()`/`OnEnable()` order -> fragile race conditions (e.g., Game Over scoring runs before `WaveSpawner.StopSpawning()`).
- **Immutable Delegate Allocation:** Every `+=` / `-=` allocates a new `MulticastDelegate` array on the Managed Heap -> never subscribe/unsubscribe inside hot loops.
- **Call Stack Blindness:** Global Message Bus severs caller-callee links (`Caller -> Bus.Publish() -> Delegate.Invoke() -> Subscriber`). Breakpoints cannot inspect who constructed a bad payload or what mutated state mid-dispatch.

## 2. Tiered Orchestration Pattern (Preventing Race Conditions)

For critical flows (e.g., Roguelike player death), use an explicit pure C# coordinator injecting Tier 1 interfaces while keeping Tier 2 events and Tier 3 broadcasts in strict order:
```csharp
// Step 1 (Tier 1 - Interface/DI): deterministic state halt
_spawner.StopSpawning();
// Step 2 (Tier 1 - Interface/DI): lock final progression & score
_gameMode.HandleDefeat("HP_DEPLETED", CurrentScore);
// Step 3 (Tier 3 - Side-effect broadcast): audio, analytics, haptics
_eventDispatcher.BroadcastDefeatEvent(CurrentScore);
```
And expose Tier 2 `public event Action<int> OnHpChanged;` directly on the model/coordinator for UI binding.

## 3. Failure Modes of Over-Extended `static event`

Because the Publisher holds strong references to Subscribers (`MulticastDelegate._target`):
1. **Cross-Scene Managed Shell Leak + `MissingReferenceException`:** `static` is an immortal AppDomain GC Root. A destroyed `MonoBehaviour` that forgot `-=` keeps its Managed Shell and referenced collections alive forever, and crashes when invoked in the next scene.
2. **Disabled Domain Reload (`Enter Play Mode Options`):** Stale delegates persist across Play Mode runs unless reset via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
3. **Unit Test Pollution:** Shared static state bleeds across isolated or parallel NUnit test runs.

## 4. `ScopedEventBus<TPayload>` Implementation Rules

- **Ownership:** Owned by a bounded scope (`MatchSessionContext`, Scene, UI Screen) implementing `IDisposable`.
- **Zero-Alloc Dispatch:** Copy `_listeners` into a pre-allocated `_dispatchBuffer` before invoking (handles unsubscribe-during-publish safely); fall back to `_listeners.ToArray()` only on re-entrant nested `Publish()` (`_isDispatching == true`).
- **No Lingering Refs:** Always call `_dispatchBuffer.Clear()` and `_isDispatching = false` inside a `finally` block.
- **Idempotent `SubscriptionToken : IDisposable`:**
  - Duplicate subscribe returns `SubscriptionToken.Empty` (disposing a redundant token never drops the active registration).
  - Double `Dispose()` is a safe no-op; disposing a token after the bus is disposed does not throw.
  - Keep the token owned by the subscriber; never park it undisposed in a longer-lived container.
- **Deterministic Teardown (`Dispose()`):** Set `_isDisposed = true`, clear `_listeners` and `_dispatchBuffer`, and throw `ObjectDisposedException` on subsequent `Subscribe`/`Publish`. Verify reclamation in NUnit with a `WeakReference` GC test (`GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Assert.IsFalse(weakRef.IsAlive);`) — isolate creating and subscribing the target inside a `[MethodImpl(MethodImplOptions.NoInlining)]` helper method so Debug-mode JIT does not extend local variable lifetimes and pin the target in the test frame.

## 5. Curated `static` Hub Rules

Acceptable **only** when ALL 3 hold: (1) genuinely app-wide (Analytics, Connectivity, Global Audio Mute), (2) holds zero per-match/per-scene mutable state, (3) strictly typed curated channels + `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` reset method (also called in NUnit `[TearDown]`).

## 6. Ecosystem Messaging Options

- **`UnityEvent`:** Inspector-serialized and designer-wireable, but carries higher runtime overhead and weaker refactor safety than C# delegates — reserve for low-frequency designer-wired scene/UI hooks.
- **MessagePipe:** Zero-allocation, DI-friendly pub/sub messaging library (integrates cleanly with VContainer) when scaling beyond a lightweight `ScopedEventBus<T>`.
- **R3:** Cysharp's modern, actively maintained reactive library replacing legacy/archived **UniRx** for composable event/state streams.
