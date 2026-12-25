# Topic H Decisions: Tools, Debug, Validation & Testing

## Interview Decisions
- **H1. Unified Game Editor (`com.puzzlekit.game-editor`) & Solvability Bot:**
  - Separate UPM Editor package running inside the game's Unity Editor, writing all levels/configs directly to the game's `Assets/` (never into the package).
  - **Built-in Shared Tabs:**
    - **Levels:** list, reorder, duplicate, difficulty tag, schema validation, 1-click Playtest current level, bulk Export/Import JSON, 1-click Publish to Static CDN (`ILevelPublisher`).
    - **Config Tabs:** Economy/Currency/Shop, Daily/Weekly Rewards, Events/Deals, Ads/Placements, Localization, Remote Config.
  - **Minimal Game-Specific Extension Points (zero Core edits):**
    - `IGameLevelEditorModule`: plugs in game-specific level authoring canvas/inspector.
    - `ILevelSolver` (optional): hooks into "Check Solvable" + async batch solvability check with timeout and minimum-move reporting; auto-enables only when the game provides a solver.
    - `IGameConfigTab` (optional): lets a game add minimal custom config tabs if needed.
- **H2. Runtime Debug Menu:**
  - Built into Core, strictly stripped from Release builds (`#if PUZZLEKIT_DEBUG || DEVELOPMENT_BUILD`).
  - Hidden gesture toggle (3-finger tap / hold top corner).
  - Capabilities: Jump to any level, Instant Win / Instant Lose, Add/Set Coin/Gem/Boosters, Wipe Save & Reset, Force Interstitial / Rewarded Ad & reset cooldowns, Virtual Time Travel (day/hour offset to test Daily/Weekly/Events/Deals), Analytics event log viewer, FPS/Memory readout.
- **H3. Validation, Build Pipeline, Tests & New Game Checklist:**
  - **Setup & Dependency Validator Window:** checks missing manifest Git dependencies (`PrimeTween`, `UniTask`, `VContainer`), missing configs/IDs/scenes/localization keys.
  - **Build Script:** standardized Android (`.aab`/`.apk`) and iOS (Xcode project) builds with Dev vs Release scripting defines and automatic versionCode/buildNumber bump.
  - **Automated Tests:** EditMode NUnit tests for Core logic (Save/Atomic/Migration, Economy, Daily/Weekly/Anti-clock, Ads cooldowns, Level sync) + PlayMode smoke tests for both 2D and 3D demos.
  - **Documentation:** `NEW_GAME_CHECKLIST.md` step-by-step guide to spin up a new game with zero Core edits.
