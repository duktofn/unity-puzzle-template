# Eliminating `Update()` UI Polling: Push Events, MVP & Reactive Binding

## 1. Real Cost of Polling UI in `Update()`

1. **String Interpolation & Boxing Churn:** `$"{hp}/{maxHp}"` or `string.Format("{0}/{1}", hp, maxHp)` lowers to `string.Format(string, object, object)` -> boxes both ints + allocates the new string (**up to 3 heap allocs/frame** = 180 allocs/sec for a single label at 60 FPS; thousands/sec across enemy health bars and cooldowns).
2. **Canvas Rebuild Pressure & Equality Guard Limits:**
   - Legacy `Text` and `TMP_Text` check `m_text == value` before dirtying the mesh, so idle polling skips rebuilds — **yet still burns CPU & GC** boxing, allocating, and comparing strings every frame.
   - Whenever a value changes (even by 1 HP or during smooth fill-bar lerps), `SetVerticesDirty()` triggers a C# **Graphic Rebuild** for the dirtied Graphic (plus any cascaded Layout Groups), which then forces a native C++ **Canvas Rebatch (`Canvas.BuildBatch`)** across **every element on the containing Canvas** (aligns with `unity-ugui-performance`).
   - **Mandatory Pairing:** Use **Push/MVP** to stop idle rebuilds + **Sub-Canvas Partitioning** to isolate dynamic HUD elements (health bars, cooldown timers, floating counters) onto separate nested `Canvas` components from static UI frames.
   - For high-frequency numeric TMP updates, pair with `TMP_Text.SetText("{0}/{1}", cur, max)` + dirty check (see `unity-csharp-zero-alloc`). Note: `TMP_Text.SetText(string, float, float)` still allocates in the Editor (Inspector string sync) and converts `int` arguments to `float` (exact up to `16,777,216`).
3. **Architectural Coupling:** Views reading `PlayerStats` directly and computing presentation rules (`hp <= maxHp * 0.2f -> Red`) violate SRP, break whenever stats refactor, and cannot be unit-tested without scenes.

## 2. Level 1: Push Model via Pure C# Events

- Pure C# Model guards mutation (`if (damage <= 0) return;`, `if (newHp != CurrentHp)`) and fires `event Action<int, int> OnHpChanged` **only when values actually change**.
- View subscribes on `Initialize(model)` (first unsubscribing any prior model), syncs initial state immediately, and **strictly unsubscribes (`-=`) in `OnDestroy()` / `OnDisable()`** to prevent strong-reference Managed Shell leaks and `MissingReferenceException`.
- Note: For UI screens that open dynamically or toggle via `SetActive(true)` after state already changed, use `ObservableProperty<T>` instead of raw events to prevent **Late Join** blank views (see `unity-events-and-messaging`).

## 3. Level 2: Model–View–Presenter (MVP)

Introduce MVP as soon as a View accumulates conditional formatting (`< 20% -> critical red`, `1500 -> "1.5K"`), multi-field aggregation, or view-state transitions:

```text
Model (Pure C# data + events)
   │ OnHpChanged
   ▼
Presenter (Pure C# IDisposable — thresholds, ratios, formatting)
   │ SetHealthRatio / SetHealthText / SetCriticalWarning
   ▼
I*View (Thin C# interface — zero UnityEngine types)
   ▲ implements
Unity*View (Humble MonoBehaviour — renders uGUI / UI Toolkit, disposes Presenter in OnDestroy)
```

### MVP Implementation Checklist
- **`IPlayerHealthView`:** Pure C# interface exposing only dumb render primitives (`SetHealthRatio(float)`, `SetHealthText(string)`, `SetCriticalWarning(bool)`). No `UnityEngine.UI` or `TMP_Text` in the interface signature.
- **`PlayerHealthPresenter : IDisposable`:** Pure C# class receiving `(Model, IView)` via constructor; subscribes to model events, calls `RefreshView()` immediately on construction, and unsubscribes in `Dispose()`.
- **`UnityHealthView : MonoBehaviour, IPlayerHealthView`:** Owns serialized uGUI / UI Toolkit refs, creates or receives the Presenter, forwards interface calls to UI widgets, and **always calls `_presenter?.Dispose()` in `OnDestroy()`**.
- **EditMode NUnit Verification (`< 5 ms`):** Implement an in-memory `FakeHealthView : IPlayerHealthView` capturing last arguments + `UpdateCount`. Verify:
  1. Initial bind renders full state without warnings.
  2. Threshold crossing (e.g., `<= 20%`) flips `LastCritical == true`.
  3. Overkill clamps ratio to `0f` and text to `"0/max"`.
  4. After `presenter.Dispose()`, subsequent model mutations do **not** increment `UpdateCount`.

## 4. Level 3: Reactive & Runtime Data Binding at Scale (MVVM vs. MVP)

- **MVP vs. MVVM:** **MVP** is Presenter-driven (the Presenter pushes imperative updates into a dumb `IView` interface — ideal for uGUI and deterministic Fake View NUnit tests). **MVVM** exposes observable properties/commands on a **ViewModel** consumed via reactive subscriptions or declarative data binding, scaling better when dozens of synchronized screens (Inventory, Shop, Equipment, Guilds, Leaderboards) make per-field C# events verbose.
- **Unity 6 UI Toolkit Runtime Data Binding:** For UI Toolkit screens in Unity 6, use the built-in runtime data binding system powered by `Unity.Properties` (`[CreateProperty]`, `INotifyBindablePropertyChanged`) to bind ViewModels directly to `VisualElement` properties without third-party reactive boilerplate.
- **uGUI / Cross-UI Reactive Libraries:** Expose `ObservableProperty<T>` or **R3** `ReactiveProperty<T>` (Cysharp's modern successor to archived **UniRx**) on Models/ViewModels.
- Views/Presenters subscribe with immediate initial value replay and register returned `IDisposable` handles for deterministic teardown in `OnDisable()` / `OnDestroy()` (`CompositeDisposable` or explicit dispose list).
- Avoid closure allocations inside hot reactive chains; keep `ObservableProperty<T>` in a pure C# Domain `.asmdef` (see `unity-events-and-messaging`).
