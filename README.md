# PuzzleKit — Unity 6.7 LTS Mobile Puzzle Template

Reusable Unity `6000.7.0f1` (URP 2D & 3D, IL2CPP) mobile puzzle template enforcing a **Zero-Core-Edit** architecture.

## Published UPM Packages (`v0.1.0`)

Add the desired packages to your game's `Packages/manifest.json`:

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM / npmjs (PrimeTween)",
      "url": "https://registry.npmjs.org",
      "scopes": ["com.kyrylokuzyk"]
    }
  ],
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.kyrylokuzyk.primetween": "1.5.3",
    "com.puzzlekit.core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.puzzlekit.core#v0.1.0",
    "com.puzzlekit.game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.puzzlekit.game-editor#v0.1.0",
    "com.puzzlekit.adapters.levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.puzzlekit.adapters.levelplay#v0.1.0",
    "com.puzzlekit.adapters.unityiap": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.puzzlekit.adapters.unityiap#v0.1.0"
  }
}
```

## Documentation
- [Template Specification](docs/TEMPLATE_SPEC.md)
- [New Game Checklist](docs/NEW_GAME_CHECKLIST.md)
- [Codebase Index](codebase.md)
