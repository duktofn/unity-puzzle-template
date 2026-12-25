---
name: unity-mobile-gpu-rendering
description: >-
  Diagnose and fix mobile GPU bottlenecks in Unity 6 URP in the correct top-down
  order: confirm GPU vs CPU Render Thread via Timeline and FrameTimingManager,
  isolate pixel vs vertex/shadow/overlay UI with the Render Scale 0.5 binary test,
  audit Frame Debugger top-down for TBR/TBDR tile memory, overdraw, and bandwidth,
  and distinguish Draw Calls from SetPass Calls. Use when mobile FPS collapses or
  phones overheat/throttle after 3-5 minutes, or before optimizing rendering.
---

# Unity 6 Mobile GPU Diagnostics, Overdraw & Bandwidth (URP)

**Never diagnose mobile GPU bottlenecks in the Unity Editor**, and never step linearly through Frame Debugger draw calls before proving which side of the pipeline is actually choking.

## 1. Strict 4-Step Diagnostic Order (Top-Down)

1. **Confirm Real Bottleneck on Target Device (CPU Timeline / `FrameTimingManager`):**
   - **GPU-bound:** Frame exceeds budget (`> 16.67 ms` at 60 FPS), Main Thread finishes early and blocks on `Gfx.WaitForPresentOnGfxThread` (or `<API>.WaitForLastPresent`), AND Render Thread stretches across **`Gfx.PresentFrame`**.
   - **VSync Idle (NOT a bottleneck):** `WaitForTargetFPS` fills the frame while FPS stays locked at `Application.targetFrameRate` (`QualitySettings.vSyncCount` is ignored on iOS/Android).
   - **CPU Render Thread-bound:** Render Thread is solid **`Gfx.ProcessCommands` / `Camera.Render`** -> optimize **SetPass Calls** (Shader Variants, SRP Batcher, Texture Atlases), NOT pixel load.
   - **`FrameTimingManager` Trap:** **NEVER** compare `cpuFrameTime` vs `gpuFrameTime` (`cpuFrameTime` includes Present/VSync waits!). Always compare `Math.Max(cpuMainThreadFrameTime, cpuRenderThreadFrameTime)` against `gpuFrameTime` AND against `targetBudgetMs` (note fixed 4-frame latency; active by default in Dev Builds).
2. **Binary Isolation — Drop URP `Render Scale` `1.0 -> 0.5` (75% fewer 3D pixels):**
   - **GPU time drops `>= 25–30%` / FPS jumps:** **3D Pixel / Fragment / Overdraw / Bandwidth bound.** Mesh decimation or Draw Call merging will barely help!
   - **GPU time barely moves (`< 10%`):** Check the 3 things unaffected by URP Render Scale: **Vertex Processing / LODs**, fixed-res **Shadow Maps**, or **`Screen Space - Overlay` UI Canvases**.
   - Inspect on-device overdraw via URP **Rendering Debugger** (**three-finger double-tap** in Dev Build; **must disable `Strip Debug Variants`** under `Project Settings > Graphics > URP Global Settings` first!).
3. **Top-Down Frame Debugger & Render Graph Viewer (Resolves ~80% of Mobile Drops):**
   - **Tier 1 (Tile Memory / Passes):** Open Unity 6 **Render Graph Viewer** (`Window > Analysis > Render Graph Viewer`) alongside Frame Debugger to verify passes merge into **Native Render Passes** without redundant tile load/store flushes. Prune accidental `CopyDepth` / `CopyColor` (`Depth Texture` / `Opaque Texture` flags), trim 64-bit HDR `Blit` chains, and check Overlay Camera redundant `Clear Depth`.
   - **Tier 2 (Shadows & Early-Z):** Disable `Cast Shadows` on small clutter/grass; trim opaque `Alpha Test` (`clip()`/`discard`) which demotes Early-Z to Late-Z and kills Mali FPK / Apple HSR.
   - **Tier 3 (Transparent, UI & Keywords):** Trim large `Alpha = 0` particle quads, disable 3D world `Camera` behind fullscreen popups, check heavy keywords (`_ADDITIONAL_LIGHTS`, `_SHADOWS_SOFT`), verify SRP Batcher.
4. **Native GPU Profilers (Remaining ~20%):** Escalate to Xcode Metal Debugger, RenderDoc, Arm Mobile Studio (Mali), or Snapdragon Profiler (Adreno) only after passes and overdraw are clean. Always benchmark at a **fixed camera angle on a cool device** before thermal throttling kicks in.

## 2. Highest-ROI Pre-Launch Rules (Overdraw & Tile Bandwidth)

1. **Draw Calls != GPU Work:** Draw Calls tax the **CPU + Driver**; **SetPass Calls (PSO state switches)** are the real CPU killer (500 Draw Calls / 5 SetPass >> 80 Draw Calls / 80 SetPass). Thermal collapse after 3–5 minutes is **LPDDR Memory Bandwidth & Overdraw**, not draw calls.
2. **Protect On-Chip Tile Memory (TBR/TBDR & Unity 6 Render Graph):** Keep **Render Graph** enabled (Unity 6 URP default — merges passes into Native Render Passes to keep attachments in tile memory) and uncheck unused `Depth Texture` / `Opaque Texture`. On Arm Mali & Apple TBDR, **4x MSAA on a 32-bit color buffer (LDR or Unity 6 URP's default 32-bit `R11G11B10f` HDR)** resolves inline in tile memory (`MTLStorageModeMemoryless` / `LAZILY_ALLOCATED`) and is nearly free for DRAM bandwidth; what kills TBDR is **(a) 64-bit HDR + 4x MSAA** (8× tile storage vs 32-bit 1×) or **(b) breaking inline resolve** (forcing MSAA store/load to DRAM via `Opaque Texture` / `CopyColor` / custom blit).
3. **Eliminate Invisible Overdraw:** Pause the 3D world `Camera` behind stacked fullscreen popups via a reference-counted guard; for UI click blockers, use **`Graphic.color = Color.clear` + `CanvasRenderer.cullTransparentMesh = true`** (**NEVER `Alpha = 0.01`**!).
4. **Cap `Render Scale` at `0.75–0.85` Safely (UI Blur Trap):** Cuts 28–44% of shaded 3D pixels, **but** URP `renderScale` scales both Base and Overlay Cameras (`Screen Space - Camera` UI turns blurry!). Keep crisp HUD text on **`Screen Space - Overlay`** (`DrawScreenSpaceUIPass` runs post-upscale). Switch per-tier URP Assets via `QualitySettings.SetQualityLevel` (at startup/settings only) — never mutate shared `.asset` files at runtime.

## References (Load on Demand)

- CPU Timeline markers, `FrameTimingManager` exact fields & zero-alloc classifier, Render Scale 0.5 binary search, Unity 6 Render Graph Viewer, Top-Down Frame Debugger 3 Tiers & Native GPU Profilers: [gpu-diagnostics-and-frame-debugger.md](./references/gpu-diagnostics-and-frame-debugger.md)
- Draw Call vs SetPass internals, TBR/TBDR Tile Memory, 32-bit vs 64-bit MSAA inline resolve, Unity 6 Render Graph, pre-launch Overdraw/Bandwidth checklist, `FullScreenPopupRenderGuard`, UI blur trap & Quality presets: [overdraw-bandwidth-and-urp-mobile.md](./references/overdraw-bandwidth-and-urp-mobile.md)
