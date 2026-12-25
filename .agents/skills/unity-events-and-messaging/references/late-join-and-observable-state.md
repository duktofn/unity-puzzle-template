# Late Join in Observer Pattern & State-Aware `ObservableProperty<T>`

## 1. Why Stateless Events Fail for Persistent State (The Late Join Trap)

- **Event:** A stateless point-in-time occurrence (*"Took 50 damage"*, *"Jumped"*). `event Action<T>` discards data the instant `Invoke()` finishes.
- **State:** A continuous persistent value (*"Current speed = 80 km/h"*, *"HP = 150/200"*). Any consumer activating later needs the current value immediately.
- **Late Join Bug:** Vehicle accelerates to 80 km/h and cruises with zero delta -> player later opens Dashboard HUD (via Addressables or `SetActive(true)`) -> HUD subscribes to `OnSpeedChanged` in `OnEnable()` -> displays stale `0 km/h` until the next speed mutation.

### Why Common Workarounds Fail
1. **Initialization Conventions / Script Execution Order** (*"UI subscribes in Awake, gameplay fires in Start"*): Shatters immediately under **async Addressables UI instantiation**, **Enable/Disable cycles** (`Awake` never re-runs on `SetActive(true)`), and multi-developer teams.
2. **Direct Pull in `OnEnable()`** (`UpdateDisplay(vehicle.CurrentSpeed)`): Couples UI directly to concrete `VehicleController` (breaks reuse across vehicles/entities and introduces async `NullReferenceException` races).

## 2. State-Aware Architecture: Subscribe-and-Invoke Replay

Unify state persistence + notification in a pure C# `IObservableProperty<T>` / `ObservableProperty<T>` (lightweight, zero-dependency alternative to `BehaviorSubject<T>` or **R3**, Cysharp's modern successor to legacy/archived **UniRx**; keep in a pure C# Domain `.asmdef` with zero `UnityEngine` dependency):

### Key Design Rules
1. **Copy-on-Write (`Action<T>[] _observers`):**
   - `SetValue(T newValue, bool forceNotify = false)` grabs `var snapshot = _observers;` and iterates with `for` -> **0 B GC Alloc** on continuous state updates, safe against unsubscribe-during-notify.
   - `Subscribe` / `Unsubscribe` allocate a new array under `lock (_lock)` (cold path only) and check `Array.IndexOf` to prevent duplicate registrations.
2. **Equality Deduplication:** Skip notifications when `!forceNotify && _comparer.Equals(_value, newValue)` (prevents wasteful UI/Canvas rebuilds).
   - **Critical Struct Trap:** Any custom `struct` used as `T` **MUST implement `IEquatable<T>`**, or `EqualityComparer<T>.Default` falls back to `ValueType.Equals` and boxes on every mutation.
3. **Flexible Replay Flag:** `IDisposable Subscribe(Action<T> observer, bool notifyImmediately = true)` — replays current `_value` synchronously on subscribe by default (fixes Late Join on frame 0), while allowing `notifyImmediately: false` for delta-only listeners (e.g., SFX/VFX triggers).
4. **Exception Isolation:** Wrap each observer callback in `try/catch` routing to an injectable static `ExceptionLogger` (wired at bootstrap to `Debug.LogException`) so one broken view never aborts sibling observers.
5. **Lazy Property Initialization on `MonoBehaviour` Publishers:**
   `public IObservableProperty<float> SpeedProperty => _speedProperty ??= new ObservableProperty<float>(initialSpeedKmh);` — protects against views subscribing before publisher `Awake()` executes.
6. **Mandatory `IDisposable` Teardown:** Subscribers still hold strong refs inside `Action<T>.Target`; Views **must** dispose `_subscription?.Dispose(); _subscription = null;` in `OnDisable()` / `OnDestroy()`.

## 3. Synchronization Pattern Comparison

| Metric | Standard `event Action` | Polling in `Update()` | Custom `ObservableProperty<T>` | Reactive (R3 / legacy UniRx) |
|---|---|---|---|---|
| **Late Join** | Fails (blank/stale view) | Works, wastes CPU/GC | Solved via instant replay | Solved (`BehaviorSubject` / `ReactiveProperty`) |
| **Decoupling** | High | Low (couples to concrete model) | High (depends on `IObservableProperty<T>`) | High (composable streams) |
| **Hot-Path GC** | 0 B on invoke | String/boxing churn | **0 B on `SetValue`** (COW array) | Depends on operator chain |
| **Best Fit** | Ephemeral events (SFX, hit, jump) | Quick throwaway prototypes | Persistent UI/domain state (HP, speed, gold) | Complex stream composition/throttling |
