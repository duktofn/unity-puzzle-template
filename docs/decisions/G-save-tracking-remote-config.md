# Topic G Decisions: Save, Tracking & Remote Config

## Interview Decisions
- **G1. Save System:**
  - **Format & Safety:** JSON with `schemaVersion` + linear migration pipeline; atomic write (`.tmp` → flush → swap) with `.bak` auto-recovery on corruption; lightweight checksum/obfuscation against casual tampering.
  - **Save Triggers:** On level completion (**both Win and Lose**), after every successful transaction (IAP, currency spend), after claiming any reward, on Settings change (debounced), and on app backgrounding / quit (`OnApplicationPause(true)` / `OnApplicationFocus(false)`).
  - **Data Scope:** Current level & per-level progress/fail stats, inventory/boosters, currencies, rewards/streaks, events/deals timers, settings, first/last login timestamps, plus extensible per-game custom save sections (registered without editing Core).
  - **Cloud Save:** Deferred to later phase; leave an `ICloudSaveProvider` seam ready for future Auth integration.
- **G2. Analytics / Tracking & Session Definition:**
  - Wrapped behind `IAnalyticsService` (supporting multi-collector fan-out + Editor Console/Fake adapter).
  - Default production adapter targeting **Firebase Analytics** (isolated SDK adapter assembly; easy to add Unity Insights Events / GameAnalytics without editing Core).
  - Naming convention: `snake_case` events covering all 7 required metric groups (`session_start`/`session_end`, `level_start`/`level_complete`/`level_fail` with attempt duration & fail count, `booster_used` counts per attempt, first & last login timestamps, `ad_interstitial_shown` & `ad_rewarded_shown` per session and per placement).
  - **Session Rule:** Backgrounding longer than a configurable timeout (**30s default**) starts a new session on resume; shorter interruptions (e.g., watching an ad or brief app switch) stay in the same session.
- **G3. Remote Config & Crash Reporting:**
  - **Remote Config:** Lightweight JSON hosted alongside `levels_manifest.json` on the same static CDN, accessed via `IRemoteConfigService` (editable & publishable directly from the Game Editor). Overrides hot parameters: prices, Ads cooldowns/minLevel/triggers, Event/Deal enable flags & schedules.
  - **Crash Reporting:** Isolated adapter seam (Firebase Crashlytics adapter when Firebase SDK is installed; falls back cleanly to Editor Fake / default store crash reports).
