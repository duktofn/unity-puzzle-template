---
name: unity-ui-architecture
description: >-
  Architect allocation-safe, testable Unity 6 UI without Update() polling:
  progress cleanly from Push C# Events to Model-View-Presenter (MVP) and Reactive
  Data Binding, separate presentation logic from Humble MonoBehaviour Views, and
  pair push architecture with uGUI Sub-Canvas Partitioning. Use when refactoring
  Update() HUD polling, structuring MVP presenters and Fake View NUnit tests,
  decoupling UI from Gameplay, or reducing uGUI Canvas Rebuild overhead.
---

# Unity 6 UI Architecture (Polling -> Events -> MVP -> Reactive)

**Unbreakable Boundary:** **UI may know Gameplay; Gameplay must NEVER know UI.** Gameplay stays oblivious to uGUI, UI Toolkit, or headless test runners.

## 1. 4-Level UI Architecture Progression

Match UI abstraction depth to actual complexity — do not import heavy frameworks for 5 screens, and do not keep polling past prototype validation.

| Level | Pattern | When to Use | Key Trade-off |
|---|---|---|---|
| **Level 0: Polling in `Update()`** | Read model & format text every frame | 48h throwaway game jam only (deliberate debt to pay down immediately) | Continuous string/boxing GC churn, wasted CPU, untestable coupling |
| **Level 1: Push C# Events** | Pure C# Model emits `event Action<...>` only when state changes; View subscribes | Simple HUDs (<= 5–10 screens) with minimal formatting logic | Resolves ~80% of perf issues cheaply; requires strict `-=` cleanup |
| **Level 2: MVP (Model–View–Presenter)** | Pure C# `IDisposable` Presenter observes Model, computes rules, drives thin `IView` interface; `MonoBehaviour` is a Humble View | **Trigger:** View starts accumulating `if/else` thresholds, currency/number formatting (`1.5K`), or singleton queries | 100% presentation logic testable in Unity 6 EditMode NUnit via Fake View |
| **Level 3: Reactive / Data Binding** | `ObservableProperty<T>`, **R3** (modern successor to archived UniRx), or **Unity 6 UI Toolkit Runtime Data Binding** (`Unity.Properties`, `[CreateProperty]`, `INotifyBindablePropertyChanged`) | Large UI ecosystems (Shop, Inventory, Equipment, Guilds, Leaderboards) with Late Join views (MVVM ViewModel + Data Binding vs Presenter-driven MVP) | Eliminates manual event boilerplate; manage subscriptions via `IDisposable` / `CompositeDisposable` |

## 2. Core UI Rules & Performance Boundaries

1. **Architecture Stops Idle Rebuilds; Sub-Canvas Partitioning Handles Dynamic Ones:**
   - Event-driven / MVP UI eliminates Canvas Rebuilds when data is idle.
   - When values change dynamically (moving health bars, ticking timers, bar lerps), changing a single text/graphic calls `SetVerticesDirty()`, triggering a C# **Graphic Rebuild** for that dirtied Graphic (plus any cascaded Layout Groups) and forcing a native C++ **Canvas Rebatch (`Canvas.BuildBatch`)** across **every element on the containing Canvas**. Isolate high-frequency elements onto dedicated **Sub-Canvases** separate from static HUD chrome.
2. **Do Not Trust `.text` Equality Guards as Excuse to Poll:** `Text.text` and `TMP_Text.text` skip mesh rebuild when `m_text == value`, but `$"{hp}/{maxHp}"` in `Update()` still boxes integers, allocates strings (up to 3 allocs/frame), and runs character comparisons 60x/sec.
3. **Humble View Discipline:** Concrete `MonoBehaviour` Views implement a thin `I*View` interface (`SetHealthRatio`, `SetHealthText`, `SetCriticalWarning`) with **zero branching or domain math**. Always dispose `_presenter?.Dispose()` in `OnDestroy()` (or unsubscribe in `OnDisable()`).
4. **Profile Before Guessing:** Confirm on a target device Development Build (Profiler Timeline + Allocation Callstacks) whether frame spikes come from C# logic, uGUI Canvas Rebuild mesh generation, or GC sweeps.

## Related Skills

- uGUI C# Rebuild vs C++ Rebatch, Sub-Canvas partitioning, Root vs Sub-Canvas toggling, and 3-Tier enemy health bars: `unity-ugui-performance`
- Solving Late Join blank views with `ObservableProperty<T>` & `ScopedEventBus<T>`: `unity-events-and-messaging`
- Zero-alloc `TMP_Text.SetText` + dirty check & lookup tables: `unity-csharp-zero-alloc`
- Breaking Direct Inspector prefab references on 20+ UI modals via Pure Local Addressables: `unity-addressables`

## References (Load on Demand)

- `Update()` polling cost, uGUI Canvas Rebuild & Sub-Canvas Partitioning, Level 1 Push Events, Level 2 MVP (`IView` + `IDisposable` Presenter + Fake View NUnit tests), Level 3 Reactive Binding: [ui-polling-to-mvp-and-reactive.md](./references/ui-polling-to-mvp-and-reactive.md)
