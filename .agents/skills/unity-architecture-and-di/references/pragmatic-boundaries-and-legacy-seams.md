# Pragmatic Prototype Boundaries & Legacy Singleton Seams

## 1. 2-Week Deadline: Disposable Architecture

**Core principle:** *Fast internals, strict external boundaries.* Accept quick/messy code inside a component, but keep its external boundary isolated so a mechanic pivot means deleting one script instead of rewriting the game.

### Three Non-Negotiable Boundaries
1. **Flow Coordinator Singleton OK; God State NEVER:** A slim `GameCoordinator.Instance` may orchestrate macro flow (`StartGame()`, `PauseGame()`, `GameOver()`), **never** store mutable domain data (HP, inventory, damage math).
2. **Unidirectional UI <- Gameplay via Events:** UI changes constantly during UA/A-B tests. Gameplay emits `event Action<...>` and never references UI views; UI subscribes in `OnEnable()` and strictly unsubscribes (`-=`) in `OnDisable()`.
3. **Blackbox Feature Components:** Split `PlayerController` into detachable components (`PlayerMovement`, `PlayerWeapon`, `PlayerCollector`). Isolate volatile rules behind a lean interface (`IWeaponHandler`) that both pure C# classes and designer-editable `ScriptableObject`s (`WeaponConfigSO : ScriptableObject, IWeaponHandler`) can implement — note that implementing an interface on a `ScriptableObject` is safe **only when stateless** (no mutable per-instance fields like cooldown or ammo; keep per-entity runtime state in a separate pure C# instance).

### Repeat-Prototype ROI: Reusable Base Framework
For studios shipping frequent 2-week prototypes, invest once in a tested internal Base Framework (Game State Machine, Base UI Stack, Service Wrappers for Ads/IAP/Analytics/Save/Audio) so 100% of each 2-week sprint goes into the Core Gameplay Mechanic.

## 2. Testing & Refactoring Untouchable Legacy Singletons

**Why Moq/NSubstitute fail on `GameManager.Instance`:**
1. `Castle.DynamicProxy` generates runtime subclasses overriding `interface`/`virtual` methods — it **cannot intercept static property access** (`GameManager.Instance`) or non-virtual concrete methods.
2. `MonoBehaviour` subclasses cannot be instantiated with `new GameManager()` in pure C# NUnit tests (requires native C++ `GameObject` binding).

### 3-Level Progressive Seam Strategy

| Level | Pattern | Legacy Touch | Best When | Watch Out For |
|---|---|---|---|---|
| **Level 1** | **Adapter / Anti-Corruption Layer** | **0 lines** in `GameManager.cs` | Tight sprint / hotfix / strict freeze on legacy code | Wrapper proliferation if used indefinitely without consolidation |
| **Level 2** | **Narrow Capability Interface** (`GameManager : MonoBehaviour, IEnemyStatsProvider`) | Class signature + thin property/method | Medium features reading shared legacy state | Never extract a 50-method `IGameManager` (ISP violation); `GameManager` stays a God Class |
| **Level 3** | **Service Facade** (extract pure C# `ScoreService`, delegate from `GameManager`) | Hollow out logic + keep 1-line forwarding APIs | Touching core systems, bugfixes, stabilization sprints | **Must guard legacy `Awake()` order** with lazy init (`??=`) |

### Level 3 `Awake()` Order Safety Pattern
Legacy scripts often call `GameManager.Instance.AddScore()` inside their own `Awake()`/`OnEnable()` before `GameManager.Awake()` runs. Always initialize extracted sub-services lazily:
```csharp
private ScoreService _scoreService;
public ScoreService ScoreService => _scoreService ??= new ScoreService();

// Backward-compatible forwarding API for hundreds of legacy callers:
public void AddScore(int amount) => ScoreService.AddScore(amount);
```
- Inject concrete pure C# domain services directly when in-memory; extract an interface (`IScoreService`) when the service performs I/O (disk/network) or requires mocking.

### Boy Scout Rollout (Zero-Downtime Migration)
Never open a giant PR ripping out Singletons across 200 files. Instead:
1. **New features:** Forbid `.Instance` inside business logic; isolate via Level 1 or Level 2 and cover with pure C# NUnit tests.
2. **Legacy bugfixes:** Extract the buggy rule out of `GameManager` into a Level 3 pure C# service, write a failing unit test reproducing the bug, fix it, and forward from `GameManager`.
