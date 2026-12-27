# PuzzleKit Core (`com.duktofn.puzzlekit-core`)

Zero-edit core runtime, contracts, services, Editor validator, build scripts, and NUnit test suites for PuzzleKit games (Unity 6.7 LTS).

## Install via UPM Git URL

```json
"com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#v0.3.0"
```

Includes Save, Economy, Rewards, Events, Levels/CDN Sync, Ads/IAP/Analytics contracts, and Editor Validator/Build Scripts.
UI game feel presets and pooled currency FX live in `com.duktofn.puzzlekit-game-feel`.
Required peer packages in your game's `Packages/manifest.json`: `com.cysharp.unitask`, `jp.hadashikick.vcontainer`.
Run **Window > PuzzleKit > Setup & Dependency Validator** after importing.
