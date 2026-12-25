# Topic F Decisions: Ads

## Verified Documentation Note
- Confirmed against current Unity 6 docs: `Advertisement Legacy` is deprecated. Official package is **Ads Mediation (`com.unity.services.levelplay`, LevelPlay SDK 9.x)** with Unity Ads as default ad network, wrapped behind `IAdService` + Editor `FakeAdService` in an isolated SDK adapter assembly (`PuzzleKit.Adapters.LevelPlay`).

## Interview Decisions
- **F1. Ad Formats & Remove Ads Behavior:**
  - LevelPlay (`com.unity.services.levelplay`) supporting **Interstitial + Rewarded** plus an optional **Banner** hook (off by default).
  - **Remove Ads mode is configurable per game** (`RemoveAdsMode`):
    - `DisableForcedAdsOnly`: disables Interstitial + Banner, keeps Rewarded Ads opt-in.
    - `AdFreeWithRewardCaps`: disables Interstitial + Banner AND allows claiming Rewarded placements without watching ads (respecting configured daily caps).
- **F2. Ad Placements & Unified Game Editor Configuration:**
  - Full data-driven `AdsConfig` (Rewarded placements with ID, reward, unlock condition, daily cap, cooldown; Interstitial with `minLevel`, `firstAdDelay`, `cooldownBetweenInter`, `cooldownAfterRewarded`, configurable triggers Win/Lose/Restart/Home; Remote Config overridable).
  - **Architectural Expansion:** Designers configure *all* game configs (Levels, Economy, Rewards, Events/Deals, Ads, Localization) through a single unified **Game Editor** window (evolving the Level Editor package into a modular **PuzzleKit Game Editor** with pluggable tabs, zero code edits for designers).
- **F3. Audience, Privacy Consent & Ad Failure Handling:**
  - Default **General Audience** (with configurable `ChildDirected` / COPPA flag per game).
  - Standard **iOS ATT + GDPR/UMP** consent flow behind `IConsentService` before Ads initialization; expose **Privacy Options** button in Settings for GDPR regions.
  - Unloaded Ad: auto-reload; Rewarded button gracefully indicates "Ad not ready" (no reward); Interstitial skips silently without blocking gameplay.
  - Closed-early Rewarded Ad: strictly grants **no reward**.
