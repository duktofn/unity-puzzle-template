# Topic C Decisions: Architecture

## Interview Decisions
- **C1. Boot Scene & VContainer LifetimeScope Hierarchy:**
  - `RootLifetimeScope` (`DontDestroyOnLoad` from Boot scene) hosts Core services + Persistent UI (Loading, Global Popups, Audio).
  - Context-scoped Child LifetimeScopes per scene (`HomeScope`, `GameplayScope`) so gameplay state and memory are cleanly disposed when leaving gameplay, without enforcing a fixed gameplay scene structure.
- **C2. Staged Async Boot Flow (UniTask):**
  - **Stage 1 (Local Critical — sequential):** Config → Save → Audio/Settings → Localization → UI Root.
  - **Stage 2 (Network / SDK — parallel with short timeout):** Server Time, Remote Level Sync, Remote Config, Ads, IAP, Analytics.
  - **Stage 3 (Navigation):** Transition to Home (or jump straight to Level 1 for first-time users, configurable via config).
- **C3. Offline & SDK Failure / Timeout Policy:**
  - **Graceful Degradation + Bounded Background Auto-Retry:**
    - Offline play works 100% (Gameplay, local Save, local/cached Levels).
    - Online-dependent features (Daily/Weekly pending server time verification, IAP, Ads, Remote Level Sync) disable gracefully with a concise user message and automatically re-enable once connectivity/sync succeeds.
