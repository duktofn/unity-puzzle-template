# Mobile GPU Diagnostics: Profiler Timeline, FrameTimingManager & Frame Debugger

## 1. Reading CPU Timeline Correctly on Mobile

Desktop GPUs have dedicated GDDR VRAM; mobile GPUs (Apple TBDR, Arm Mali / Qualcomm Adreno TBR) share low-power LPDDR RAM with the CPU and throttle aggressively when warm. Always profile a **Development Build on target hardware** from a **fixed camera angle on a cool device**.

- **`Gfx.WaitForPresentOnGfxThread` Hierarchy Trap:** Showing 18 ms inside CPU Usage Hierarchy does **not** mean C# or CPU is slow. Switch to **Timeline View** and compare Main Thread vs Render Thread:
  - **GPU-Bound:** Total frame `> targetBudgetMs` (e.g., `> 16.67 ms`), Main Thread finishes in 3–4 ms and waits in `Gfx.WaitForPresentOnGfxThread` (or `<API>.WaitForLastPresent`), while Render Thread stretches across **`Gfx.PresentFrame`**.
  - **VSync Idle (Healthy):** `WaitForTargetFPS` fills idle time while FPS is locked to `Application.targetFrameRate` (OS compositor enforces VSync on iOS/Android; `QualitySettings.vSyncCount` is ignored).
  - **CPU Render Thread-Bound:** Render Thread is packed with `Gfx.ProcessCommands` and `Camera.Render` without reaching `Gfx.PresentFrame` -> caused by excessive SetPass Calls / state switches.

## 2. `FrameTimingManager` API Pitfalls & Zero-Alloc QA Classifier

Unity's GPU Usage Profiler module often fails on mobile Vulkan/OpenGL ES or when Graphics Jobs are enabled. Use `FrameTimingManager` (Vulkan/Metal) for on-device QA telemetry with three strict rules:
1. **Never use `FrameTiming.cpuFrameTime` for CPU vs GPU comparison:** It measures total wall time including `WaitForPresent` and `WaitForTargetFPS`. On a GPU-bound 33.33 ms VSync-quantized frame, `cpuFrameTime` also reads 33.33 ms! Always use `Math.Max(cpuMainThreadFrameTime, cpuRenderThreadFrameTime)` as active CPU time.
2. **Always check frame budget first:** `CPU = 3.5 ms`, `GPU = 7.5 ms` on a `16.67 ms` budget is **`WithinBudget`**, not `GpuBound`.
3. **Activation & Latency:** Always enabled in Editor and Development Builds (enable `Player Settings > Other Settings > Rendering > Frame Timing Stats` only for Release Builds); guard with `FrameTimingManager.IsFeatureEnabled()`; ignore invalid `gpuFrameTime <= 0` / `NaN` / `Infinity` (unsupported OpenGL ES drivers); remember **fixed 4-frame async delay** and pre-allocate `new FrameTiming[1]` + rolling ring buffer (`0 B` GC in `Update()`).

## 3. Binary Isolation Before Opening Frame Debugger

Unity **Frame Debugger does NOT measure GPU milliseconds** — never step through 500 draw calls blindly. Narrow the stage first:
1. **URP `Render Scale` `1.0 -> 0.5` Test** (cuts 3D shaded pixels by 75%):
   - Reduction `>= 30%` -> **Fragment / Overdraw / Pixel Bandwidth bound**.
   - Reduction `< 10%` -> **Vertex Processing (LODs/skinning)**, fixed-res **Shadow Maps**, or **`Screen Space - Overlay` UI** (bypasses Render Scale).
   - Reduction `10–30%` -> **Mixed GPU load**.
2. **Fast Subsystem Toggles:** Toggle Post-Processing, Shadows / Additional Lights, and Particle VFX / Overlay UI individually.
3. **URP Rendering Debugger (Overdraw View):** Open `Window > Analysis > Rendering Debugger` (or **three-finger double-tap** in Dev Build) -> Overdraw mode. **Gotcha:** Uncheck **`Strip Debug Variants`** in `Project Settings > Graphics > URP Global Settings` before building Dev Builds or Overdraw mode is stripped out.

## 4. Top-Down Frame Debugger & Unity 6 Render Graph Viewer (3 Priority Tiers)

Collapse child draws first and audit in strict top-down order:
1. **Tier 1 — Render Passes & TBDR Tile Flushes (Render Graph Viewer + Frame Debugger):**
   - **Unity 6 Render Graph Viewer (`Window > Analysis > Render Graph Viewer`):** Render Graph is enabled by default in Unity 6 URP and merges compatible passes into **Native Render Passes** so attachments stay in on-chip tile memory. Inspect the resource timeline here first to spot unexpected `Load` / `Store` flushes, broken Native Render Pass merges, or memoryless MSAA buffers forced to resolve/store to DRAM.
   - **Frame Debugger Pass Scan:** Scan `MainLightShadow`, `DepthPrepass`, `DrawOpaqueObjects`, `CopyDepth`, `CopyColor`, `DrawTransparentObjects`, `PostProcessing`, `FinalBlit`. Eliminate forgotten `CopyDepth`/`CopyColor`, multi-pass full-res 64-bit HDR `Blit`s, and redundant Overlay Camera `Clear Depth`.
2. **Tier 2 — Shadow Casters & Opaque Early-Z:** Expand `MainLightShadow` and turn off `Cast Shadows` on grass, pebbles, debris, and projectiles. In `DrawOpaqueObjects`, flag `Alpha Test` (`clip()`/`discard`) shaders that disable Early-Z / Mali FPK / Apple HSR.
3. **Tier 3 — Transparent Overdraw, UI & Shader Keywords:** Step through `DrawTransparentObjects` watching Game View for giant `Alpha = 0` particle quads and hidden fullscreen UI overlays. Check right-hand details for accidental keywords (`_ADDITIONAL_LIGHTS`, `_SHADOWS_SOFT`, `_DETAIL_MULX2`) and SRP Batcher break reasons.

## 5. When to Escalate to Native GPU Profilers

- **Unity Built-in Tools (Timeline -> Render Scale -> Frame Debugger):** Solves ~80% of mobile FPS/thermal issues quickly with direct GameObject/Material mapping.
- **Native Hardware Profilers (Xcode Metal Debugger, RenderDoc, Arm Mobile Studio, Snapdragon Profiler):** Use for the remaining ~20% once passes and overdraw are clean — gives exact per-pass ms, ALU saturation, register pressure, and Tile RAM bandwidth.
