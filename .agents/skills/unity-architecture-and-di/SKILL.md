---
name: unity-architecture-and-di
description: >-
  Control Unity dependencies, eliminate Singleton anti-patterns, choose
  scale-proportionate DI (Disposable Architecture, Pure C# DI + Composition Root,
  VContainer), structure Data-Logic-View layers, and isolate untouchable legacy
  Singletons for unit testing. Use when designing new Unity systems, scoping a
  48-hour test or 2-week prototype vs production architecture, replacing .Instance
  Singletons, or adding NUnit tests around legacy GameManager.Instance code.
---

# Unity Architecture, Dependency Control & DI

Design dependencies to flow in **one direction only**, keep `MonoBehaviour` thin, and match architectural depth to the actual project timeline and scale.

## 1. Scale-Proportionate Architecture Matrix

| Timeline / Scale | Recommended Approach | Avoid |
|---|---|---|
| **48-hour Take-Home / Small Demo** | **Pure C# DI + single Scene `CompositionRoot`** (~20 lines wiring) + narrow interfaces + EditMode NUnit tests | `Manager.Instance` (rejected as untestable/hidden dep) OR Zenject/Extenject (over-engineering / YAGNI) |
| **1–2 Week Prototype / CPI Test** | **Disposable Architecture** (fast internals, 3 strict boundaries: slim flow coordinator, unidirectional UI events, blackbox entity components) + Reusable Base Framework | Dogmatic 4-ring Clean Architecture (misses window) OR 3,000-line God `GameManager` |
| **Indie / Mid-Size (< 15–20 systems)** | **Data–Logic–View** + Manual Pure C# Constructor Injection + `GameBootstrap` Composition Root | Scattered `.Instance` singletons or premature DI container adoption |
| **Large Multi-Team / Live-Ops (> 20 systems)** | **Data–Logic–View** + Reflection-Light DI (**VContainer**, with opt-in `VContainer.SourceGenerator` for compile-time zero-reflection on IL2CPP, or lightweight **Reflex**; prefer over archived/reflection-heavy Zenject/Extenject) | Manual Constructor Hell or reflection-heavy containers bloating IL2CPP |

## 2. Core Architectural Rules

1. **One-Way Dependency Rule:** Dependencies flow strictly downward (`View -> Logic -> Data`). **UI may know Gameplay; Gameplay must NEVER know UI.** Diagram dependency arrows (`flowchart LR`) before writing code to catch cycles early.
2. **Data–Logic–View (Humble `MonoBehaviour`):**
   - **Data:** Pure C# POCOs/structs and immutable configs (see `unity-serialization-and-data-modeling`).
   - **Logic:** Pure C# classes with zero `MonoBehaviour`/`UnityEngine` dependencies -> testable in headless NUnit in `< 5 ms`.
   - **View / Bridge:** Thin `MonoBehaviour` forwarding Unity lifecycle/input/physics downward and rendering domain events upward.
3. **Avoid Singletons for Mutable Gameplay State:** Static `.Instance` creates an immortal GC Root (pinning destroyed Managed Shells via events and blocking `Resources.UnloadUnusedAssets()`), `Awake()`/`OnEnable()` init races, teardown **Zombie Objects** (lazy `new GameObject()` inside `OnDestroy`/`OnApplicationQuit`), hidden dependencies, and untestable code.
   - *Pragmatic Exceptions Only:* 48h game jams, pure stateless utilities, or single ambient diagnostics (Logger / Crash Reporter).
4. **Legacy Singletons Cannot Be Rewritten Overnight:** Apply the **3-Level Legacy Seam Strategy** + **Boy Scout Rule** (stop adding `.Instance` in new logic; extract touched legacy logic incrementally):
   - **Level 1 (Zero-Touch):** Narrow interface + thin **Adapter / Anti-Corruption Layer** wrapping `GameManager.Instance`.
   - **Level 2 (Minimal Touch):** Add narrow role-specific **Capability Interfaces** onto `GameManager` (ISP — never monolithic `IGameManager`).
   - **Level 3 (Hollow Out):** Extract pure C# sub-services (`ScoreService`), expose via **lazy init (`??=`)** on `GameManager` to guard legacy `Awake()` order, and keep one-line forwarding methods as a **Facade**.

## Related Skills

- Communication tiers (Interface/DI vs Scoped Event vs Bus) & Late Join `ObservableProperty<T>`: `unity-events-and-messaging`
- UI Polling -> Events -> MVP -> Reactive progression: `unity-ui-architecture`
- Serialization, Config/Runtime/Logic, Single Writer & immutable ScriptableObjects: `unity-serialization-and-data-modeling`
- Scalable item balancing & level pipelines: `unity-content-and-balance-pipelines`
- Crash-resilient save architecture & schema migration: `unity-save-systems`

## References (Load on Demand)

- Singleton runtime/GC/Zombie mechanics, Pure C# DI + Composition Root, DI container comparison (Singleton / Zenject / VContainer / Pure DI / SO): [singleton-and-di-tradeoffs.md](./references/singleton-and-di-tradeoffs.md)
- 2-Week Disposable Architecture (3 boundaries + Base Framework ROI), 3-Level Legacy Singleton Seams (`Adapter` / `Capability Interface` / `Service Facade` + `??=` guard), Boy Scout rollout: [pragmatic-boundaries-and-legacy-seams.md](./references/pragmatic-boundaries-and-legacy-seams.md)
