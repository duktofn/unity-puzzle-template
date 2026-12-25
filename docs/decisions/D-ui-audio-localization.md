# Topic D Decisions: UI, Game Feel, Localization & Audio

## Interview Decisions
- **D1. UI Framework, Popup Queue, Android Back, Reskin & Haptics:**
  - **Framework:** uGUI + TextMeshPro with Sub-Canvas partitioning (static vs dynamic) for mobile performance.
  - **Home Popup Queue:** Priority-ordered queue configured via ScriptableObject; displays one popup at a time on Home entry.
  - **Android Back:** Contextual handling — close active popup → tab/exit confirmation on Home → Pause during gameplay.
  - **Reskinning:** Driven by `UIThemeConfig` ScriptableObject + Prefab Variants (zero Core code edits).
  - **Haptics:** Behind `IHapticService` with a toggle exposed in Settings (alongside Music, SFX, Language).
- **D2. UI Game Feel (PrimeTween) & Preset System:**
  - Full Puzzle Juice suite driven by central `UIGameFeelPreset` ScriptableObject (with per-element override support):
    - Button press squash/stretch + release bounce + click SFX/haptic.
    - Popup backdrop dim fade + elastic scale pop-in/out.
    - Bottom tab spring slide / indicator transition.
    - Coin/Reward fly-to-HUD + rolling number counter + punch scale.
    - Smooth progress bar fill.
    - Error / insufficient-currency shake.
- **D3. Localization & Audio:**
  - **Localization:** Lightweight custom CSV/JSON table system behind `ILocalizationService` (avoids pulling Addressables into every new game), shipping with **EN + VI** starter locales, TMP Font Fallback switching per locale, and easy Google Sheets/Excel workflow.
  - **Audio:** 3-group `AudioMixer` (`Master`, `Music`, `SFX`) persisting per-channel volume and mute state; automatically mutes/pauses audio during fullscreen Ads and app backgrounding.
