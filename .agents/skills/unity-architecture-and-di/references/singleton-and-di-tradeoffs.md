# Singletons, Pure C# DI & Dependency Management Trade-offs

## 1. Low-Level Runtime Hazards of Singletons in Unity

1. **Immortal Static GC Root (2 Classic Leak Modes):**
   - **Leaked Managed Shells via Events:** Scene `MonoBehaviour`s subscribing to a persistent `DontDestroyOnLoad` Singleton event without `-=` in `OnDisable()`/`OnDestroy()` keep their C# Managed Shell and referenced arrays pinned after native destruction, expanding Boehm/Incremental GC Mark graphs every scene change.
   - **Pinned Native Assets:** Direct field references to `AudioClip`, `Texture2D`, or `Sprite` on a persistent Singleton prevent `Resources.UnloadUnusedAssets()` from reclaiming tens of MB of native RAM.
2. **`Awake()` / `OnEnable()` Initialization Race Conditions:**
   - Unity runs `Awake()` + `OnEnable()` on GameObject A before `Awake()` on GameObject B in non-deterministic serialization order. Calling `AudioManager.Instance` inside `OnEnable()` intermittently throws `NullReferenceException`.
3. **Teardown Zombie Objects (Lazy Instantiation Trap):**
   - A lazy getter (`if (_instance == null) _instance = new GameObject(...).AddComponent<T>()`) fires when another script's `OnDestroy()` calls `GameManager.Instance` after `GameManager` was already destroyed during scene unload or `OnApplicationQuit()` -> spawns a lingering Zombie GameObject into the next scene / Editor cleanup warnings.
4. **Disabled Domain Reload Stale State (`Enter Play Mode Options`):**
   - When Domain Reload is disabled for faster Play Mode entry, `static _instance` (and static state fields) persist across Play Mode sessions, pointing to destroyed instances or stale match data unless explicitly reset via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`.
5. **Architectural Bottlenecks:** Hidden method-body dependencies (cannot reuse a module without dragging half the repo), loss of global state ownership (multiple systems mutating `GameManager.Instance.PlayerScore`), and broken unit testing (cannot mock static `.Instance` or `new MonoBehaviour()`).

## 2. Pure C# DI + Composition Root Pattern

Master manual Pure C# Constructor Injection before introducing any DI framework (prevents `[Inject]` abuse):
1. **Separate Pure Domain from Persistence & Engine:** Define narrow interfaces (`ICurrencyWallet`, `ICurrencyStorage`, `IEnemyStatsProvider`, `IAudioService`) and implement business rules in pure C# classes (`CurrencyWallet`, `CombatProcessor`) taking interfaces via constructor.
2. **Thin Scene Bridge / Composition Root:** One startup `MonoBehaviour` (`GameBootstrap` / `AquariumCompositionRoot`) instantiates concrete services in `Awake()` and injects them into presenters/controllers (`Initialize(...)`).
3. **Headless NUnit Verification (`< 5 ms`):** Test domain classes directly and test presenters/coordinators with lightweight in-memory `Fake`/`Stub`/`Spy` doubles — zero Unity Scenes, zero Play Mode overhead.
4. **Thread-Safety Note (C# Job System):** Never mutate domain services or raise UI events from `IJob` worker threads; push into `NativeQueue<T>` and drain on Main Thread after `jobHandle.Complete()`.

## 3. Dependency Management Comparison Matrix

| Metric | Static Singleton | Direct `[SerializeField]` | Reflection DI (Zenject / Extenject — archived) | Reflection-Light DI (VContainer / Reflex) | Pure C# DI + Composition Root | ScriptableObject Architecture |
|---|---|---|---|---|---|---|
| **Setup Speed** | Instant | Fast | Slow (`Context`, `MonoInstaller`) | Moderate (pure C# bindings) | Fast (~20 lines wiring) | Fast (Editor assets) |
| **External Dep / IL2CPP** | 0% | 0% | Heavy reflection, AOT stripping risk, slower builds | Reflection cache at build time; opt-in `VContainer.SourceGenerator` for IL2CPP zero-reflection (structs/nested/private fall back) | 0% (plain C#) | 0% (built-in Unity) |
| **Unit Testability** | Fragile (needs Play Mode) | Moderate | Clean (container mocks) | Clean (container mocks) | Clean (ms NUnit) | Clean (`CreateInstance<T>()`) |
| **Lifecycle & Visibility** | Hidden deps, GC roots, Zombies, stale reloads | Prefab merge conflicts, broken Inspector links | Deterministic via Scopes (runtime binding errors) | Deterministic via Scopes | Explicit in constructors; manual teardown | Needs strict asset governance & immutability |
| **Best Fit** | 48h jams, stateless utils, ambient Logger | Local prefab child wiring | Legacy teams already on Zenject (archived/unmaintained) | Large multi-team mobile/IL2CPP (> 20 services); **Reflex** for minimal-footprint DI | 48h tests, indie & mid-size (< 15–20 services) | Designer-tuned data channels |
