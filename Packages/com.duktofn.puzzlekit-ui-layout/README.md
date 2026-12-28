# PuzzleKit UI Layout (`com.duktofn.puzzlekit-ui-layout`)

Reusable portrait (`1080x2340`) casual puzzle UI layouts, extensible navigation & Home popup orchestration, and a 1-click prefab/scene builder for PuzzleKit games (Unity 6.7 LTS). Static labels use `Image` sprites; `TMP_Text` is reserved for real-time dynamic values and the Settings language `TMP_Dropdown`.

## Install via UPM Git URL

```json
"com.duktofn.puzzlekit-ui-layout": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-ui-layout#com.duktofn.puzzlekit-ui-layout@0.2.0"
```

## Included Views & Tools

- **Loading & Menu:** `LoadingScreenView`, `TopHudBarView`, `MainMenuNavigationView` (dynamic `TabEntry[]` by string `Id` + runtime `SetTabVisible`, shipping default `"shop"` placeholder / `"home"` / `"settings"` tabs), `HomeScreenView` (generic `HomePopupButtonSlot[]` + bounded scrollable left/right `ScrollRect` rails + per-slot pulsing badges), `SettingsTabView` (`TMP_Dropdown` locale picker, audio/haptics, privacy).
- **Home Popups & Coordination:** `IHomePopup`, `HomePopupIds`, `HomePopupButtonSlot`, `HomePopupCoordinator` (single-modal lock, double-tap protection, `HomePopupQueue` + `AndroidBackHandler` + tab-switch coordination), and `DailyWeeklyLoginPopupView` + `WeeklyDaySlotView` (Daily card + 3×2 Weekly grid D1–D6 + tall D7 card).
- **Gameplay & End Flow:** `GameplayHudView`, `BoosterOptionSlotView`, `LevelDifficultyIntroView` (Easy / Hard / SuperHard), `GameplayPausePopupView`, `WinPopupView` (2-phase Reward → Navigation), `LosePopupView` (2-phase Revive → Navigation).
- **Editor Builder:** **Tools > PuzzleKit > UI Layout > Build UI Layout Prefabs & Preview Scene** (`UILayoutBuilder`).

## Required Peer Packages

Add these to your game's `Packages/manifest.json`:

- `com.duktofn.puzzlekit-core` (`0.3.0`+)
- `com.duktofn.puzzlekit-game-feel` (`0.3.1`+)
- `com.cysharp.unitask`
- `com.kyrylokuzyk.primetween` (requires the `com.kyrylokuzyk` scoped registry, e.g. `https://registry.npmjs.org`)
- `com.unity.ugui`

See full usage guide in `docs/wiki/com.duktofn.puzzlekit-ui-layout.md`.
