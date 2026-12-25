# Topic E Decisions: Economy, Rewards, Events & IAP

## Interview Decisions

- **E1. Dual Currencies:**
    - Default names: **Coin** (Soft) and **Gem** (Hard/Premium), both customizable (name, icon, ID) via `CurrencyConfig`.
    - Gem can be earned in small amounts from gameplay/rewards (Daily, Weekly, Milestones, Ads) and purchased via IAP.
    - One-way conversion allowed via Shop bundles (`Gem → Coin`; no `Coin → Gem`).
    - Every spending sink configures currency type + price via config.
- **E2. Daily & Weekly Rewards (Decoupled):**
    - Daily Reward and Weekly Reward are **two completely independent systems**, each with an `Enabled` toggle in config (games may use both, either, or neither without editing Core).
    - **Daily Reward:** Independent daily claim cycle (configurable).
    - **Weekly Reward:** Streak-based progression with a built-in extension point/mechanism for **Streak Recovery / Catch-up** (configurable cost via Currency or Rewarded Ad, toggleable per game).
- **E3. Reset Time, Anti-Clock-Tampering & Offline Handling:**
    - Reset at `00:00 UTC` (configurable offset).
    - Authoritative time sourced from HTTPS `Date` headers (own static CDN endpoint + fallback trusted HTTPS endpoints) combined with monotonic uptime (`Time.realtimeSinceStartup`) to prevent mid-session clock tampering.
    - If offline or time cannot be verified, claim buttons are locked with a clear "connection required" state.
- **E4. Home "Login" Popup:**
    - Refers to the **Daily/Weekly Check-in Reward popup** (auto-queued on Home when unclaimed rewards exist).
    - No Google/Apple account sign-in in v1 (avoids mandatory Apple Account Deletion flow before backend exists); keep an empty `IAuthService` extension seam for future Cloud Save.
- **E5. Events & Special Deals:**
    - Configured via ScriptableObjects (with future Remote JSON override support).
    - Supports two timer modes: (1) fixed UTC calendar window (validated against server time) and (2) personal countdown from unlock trigger (e.g., 24h Starter Pack after Level 5).
    - Core provides reusable Banner/Popup/Timer infrastructure; each game plugs in specific reward bundles and trigger conditions.
- **E6. Boosters, Inventory & IAP:**
    - **Inventory:** Generic string-ID inventory (`ItemConfig` per game for Boosters/Items), supporting grant/consume and purchase via Coin, Gem, or Rewarded Ads.
    - **IAP:** Unity IAP v5 (`com.unity.purchasing`, `StoreController` API) behind `IIapService` with Editor Fake adapter; supports Consumable (currency/bundles) and Non-Consumable (Remove Ads); includes mandatory iOS Restore Purchases button; local receipt validation via `CrossPlatformValidator` for Google Play and StoreKit 1 devices only (StoreKit 2 validates on device), with an extension hook for server-side validation.