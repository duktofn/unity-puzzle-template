# Topic B Decisions: Template & Gameplay Boundary

## Interview Decisions
- **B1. Core ↔ Gameplay Contract:**
  - Minimal core interface `ILevelSession` (`Load`, `Start`, `Pause`, `Resume`, `Restart`, `Dispose`, plus Win/Lose completion result) paired with optional capability interfaces (`IRevivable`, `IBoosterHandler`, etc.).
  - Games only implement capabilities they actually use; new capabilities can be added via extension interfaces without breaking existing games or editing Core.
- **B2. Communication Pattern:**
  - **Hybrid:**
    - DI Interfaces (VContainer) for direct commands/queries.
    - Scoped C# Events + `ObservableProperty<T>` for UI and reactive state (zero-alloc, late-join safe).
    - Lightweight VContainer-scoped Message Bus strictly for cross-cutting signals (Analytics, Audio, Popups).
- **B3. Level Data, Live Updates & End-of-Levels:**
  - **Format:** JSON per level + `levels_manifest.json` (with `schemaVersion`, level ID, order, difficulty, content hash) so designers can bulk Export/Import all levels cleanly between the Unity Level Editor and external tools.
  - **Live Level Updates (No Always-On Server):**
    - Ship a built-in level snapshot in the app (`StreamingAssets`/`Resources`) for full offline play from first launch.
    - Host `levels_manifest.json` + level JSON files on static CDN/object storage (e.g., Cloudflare R2 / S3 / GitHub Pages / UGS CCD — serverless, near-zero cost, always available).
    - Level Editor provides a 1-click **Publish Levels** flow via `ILevelPublisher` (uploads manifest + changed/new JSONs or exports an upload bundle — zero code edits for designers).
    - Runtime `RemoteLevelSyncService` checks manifest async with short timeout; downloads only changed/new levels to `persistentDataPath/LevelCache/` with atomic verify-and-swap. If remote/network is down, seamlessly falls back to cached remote -> built-in snapshot.
    - Keep `ILevelDataProvider` abstract so an optional Addressables adapter can be plugged in later if a game ever needs remote art assets alongside level data.
  - **End of Levels:** Configurable in `LevelConfig` (default: loop levels after a configurable tutorial cutoff; optional mode: show "Coming Soon / All Levels Complete" screen).
