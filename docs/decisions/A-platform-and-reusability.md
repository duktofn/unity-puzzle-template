# Topic A Decisions: Platform & Reusability

## Locked Constraints

- **Stack:** Unity 6.7 LTS (`6000.7.0f1`), C#, IL2CPP (no CoreCLR), PrimeTween, UniTask, VContainer.
- **Target & Display:** Mobile iOS & Android; Portrait reference `1080x2340` (19.5:9); Canvas Scaler `Expand`; full-bleed background; UI inside Safe Area; board auto-scales to remaining viewport (supports Orthographic & Perspective).
- **Render Pipeline:** URP with both 2D Renderer and Universal Renderer (3D); each game picks default renderer. Core has zero dependency on renderer, camera, or 2D/3D physics. Includes 2D & 3D demo scenes.
- **Excluded:** Root `Art/` and `Anim/` folders are external asset storage, excluded from template/packages.

## Interview Decisions

- **A1. Tablet / Wide Aspect Layout:** Standard mobile puzzle convention based on `1080` reference width — full-bleed background, top/bottom bars stretched to Safe Area, main UI panels/popups centered with max-width cap (~1080–1200pt via `ResponsiveWidthFitter`), board auto-fits central viewport _(agent-decided exact bounds)_.
- **A2. URP Quality & FPS:** Single lightweight mobile URP quality preset (HDR off by default, shared 2D/3D renderer pair), **60 FPS** default, no graphics quality toggle in Settings.
- **A3. Repo / UPM, Assemblies & Conventions:**
    - **Single Monorepo:** `Packages/com.puzzlekit.core`, `Packages/com.puzzlekit.game-editor` (consumable by new games via Git URL `?path=/Packages/...#vX.Y.Z`), `Project/` as Starter + 2D/3D Demos referencing local packages via `file:`. Keep `Art/`/`Anim/` out of Git.
    - **Assemblies:** Split `.asmdef` — `PuzzleKit.Core.Runtime`, `PuzzleKit.Core.Editor`, `PuzzleKit.GameEditor.Editor`, plus isolated `.asmdef` per third-party SDK adapter (Ads, IAP, Analytics, etc.). Core never references gameplay or concrete SDK assemblies.
    - **Naming & Style:** Package prefix `com.puzzlekit.*`, namespace `PuzzleKit.*`, standard Unity C# style (`_camelCase` private fields, `PascalCase` public members/methods, `I`-prefix interfaces, 1 primary type per file).
- **Docs Language:** Write all `docs/` files in concise English to minimize token usage.