# PuzzleKit Game Feel (`com.duktofn.puzzlekit-game-feel`)

UI game feel presets, PrimeTween animation helpers, and pooled currency fly and scatter FX for PuzzleKit games (Unity 6.7 LTS).

## Install via UPM Git URL

```json
"com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#v0.3.0"
```

## Included Components

- `UIGameFeelPreset` — ScriptableObject tuning preset for button punch, popups, tab springs, counter rolls, progress fills, and error shakes.
- `UIGameFeelPlayer` — PrimeTween animation helpers consuming `UIGameFeelPreset`.
- `CurrencyFlyAnimation` — Pooled burst-and-fly currency FX to a HUD target with optional `IAudioService` hooks.
- `CurrencyScatterAnimation` — Pooled burst-and-shrink currency scatter FX with optional `IAudioService` hooks.

## Required Peer Packages

Add these to your game's `Packages/manifest.json`:

- `com.duktofn.puzzlekit-core`
- `com.cysharp.unitask`
- `com.kyrylokuzyk.primetween` (requires the `com.kyrylokuzyk` scoped registry, e.g. `https://registry.npmjs.org`)
