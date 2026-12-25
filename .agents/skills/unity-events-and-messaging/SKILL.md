---
name: unity-events-and-messaging
description: >-
  Design traceable, leak-free, state-safe Unity communication systems: balance
  decoupling vs traceability across Interface/DI, Scoped C# Events, and Message
  Buses; choose Scoped Instance vs static Event Bus lifecycles; and solve Late
  Join synchronization with zero-alloc State-Aware ObservableProperty. Use when
  choosing events vs DI vs message bus, fixing blank/stale late-joining UI views,
  or preventing cross-scene delegate leaks and disabled Domain Reload bugs.
---

# Unity Events, Messaging & Observable State

**Code decoupling always trades off against call-stack traceability.** Match the communication mechanism to operational criticality, lifecycle scope, and whether the signal is an ephemeral **Event** or persistent **State**.

## 1. 3-Tier Communication Spectrum (Decoupling vs. Traceability)

| Tier | Mechanism | Execution & Traceability | Use For |
|---|---|---|---|
| **Tier 1: Core Flow** | **Explicit Interface / DI** (injected coordinator) | 100% deterministic order, uninterrupted call stack, trivial IDE navigation & mocking | Combat resolution, Game Over sequence (stop spawner -> lock score -> save), persistence, networking |
| **Tier 2: Feature-Local State** | **Scoped C# Event** or **`ObservableProperty<T>`** on data owner | Clear publisher instance & lifecycle, deterministic `+=` order | Model -> Presenter/UI binding, parent <-> child components, entity attributes (HP, speed, inventory) |
| **Tier 3: One-Way Side Effects** | **Message Bus / Event Aggregator** | Lowest traceability (call stack severed at `Publish`), non-deterministic registration order | Fire-and-forget signals where match logic is unaffected if listeners fail: SFX, analytics, haptics, camera shake, achievement toasts |

**The Six-Month Debugging Question:** Before adding delegate/bus indirection, ask: *"Six months from now, can a new engineer locate the root cause of a logic bug here in under 5 minutes in the IDE?"* If **no**, replace indirection with an explicit interface.

## 2. Scope & Ownership (Instance Bus vs. `static` Hub)

In C#, `publisher.OnEvent += subscriber.Handler` creates a **reverse strong reference** (`MulticastDelegate._target` pins the Subscriber):
- **Match / Scene / UI Screen Scope -> `ScopedEventBus<TPayload> : IDisposable`:** Owned by `MatchContext` / scene scope. `Dispose()` wipes `_listeners` and `_dispatchBuffer` at once (safety net even if a view forgot `-=`). Returns idempotent `SubscriptionToken : IDisposable` (no-op token on duplicate subscribe).
- **True App-Wide Signals Only** (Analytics, Auth, Connectivity, Global Audio Settings) -> **Curated `static class` Hub** (or App-Root instance if DI/mocking needed): **MANDATORY** `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` reset clearing all events to `null` (guards disabled Domain Reload).

## 3. Events vs. State & The Late Join Trap

| Signal Kind | Examples | Mechanism | Why |
|---|---|---|---|
| **Event** (stateless point-in-time occurrence) | Weapon fired, enemy hit, jump, explosion | Standard `event Action<T>` | Fire-and-forget; past occurrence has no persistent value |
| **State** (continuous persistent value) | Current HP, vehicle speed, currency, door open/closed | **State-Aware `ObservableProperty<T>`** (or `BehaviorSubject` / `ReactiveProperty`) | **Subscribe-and-Invoke Replay** delivers current value synchronously on frame 0 -> eliminates **Late Join** blank UI bugs without Script Execution Order hacks or reverse polling |

## Non-Negotiable Safeguards

1. **Always pair lifecycle cleanup:** Subscribe in `OnEnable()` / constructor -> unsubscribe `-=` or `subscription.Dispose()` in `OnDisable()` / `OnDestroy()` / `Dispose()`. Never rely on `Awake()`/`Start()` Script Execution Order for async Addressables or pooled UI.
2. **Zero-alloc hot-path dispatch:** Use reusable `_dispatchBuffer` (cleared in `finally`) for `ScopedEventBus<T>`, or **Copy-on-Write array snapshot** (`Action<T>[]`) for `ObservableProperty<T>`.
3. **Struct payloads with `ObservableProperty<T>`:** Custom structs **must implement `IEquatable<T>`**, or `EqualityComparer<T>.Default` boxes on every `SetValue()`.
4. **Domain-Reload safety:** Every `static event` or static hub requires `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` cleanup.

## References (Load on Demand)

- `MulticastDelegate` mechanics, Call Stack Blindness, 3-Tier coordinator pattern, `ScopedEventBus<TPayload>` + `SubscriptionToken` + `GlobalAppEventHub` + WeakReference GC test: [communication-tiers-and-event-bus.md](./references/communication-tiers-and-event-bus.md)
- Events vs State dichotomy, why Script Execution Order & direct polling fail, Copy-on-Write zero-alloc `ObservableProperty<T>` (`notifyImmediately`, `ExceptionLogger`, lazy init, `IDisposable`): [late-join-and-observable-state.md](./references/late-join-and-observable-state.md)
