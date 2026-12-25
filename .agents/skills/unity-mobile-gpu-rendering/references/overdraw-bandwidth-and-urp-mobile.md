# Overdraw, Tile Memory Bandwidth, Draw Calls vs SetPass & URP Mobile Tuning

## 1. Draw Calls vs. SetPass Calls & the 3 Real Mobile GPU Bottlenecks

- **Draw Call = CPU & Graphics Driver Work:** Culling, front-to-back / back-to-front Render Queue sorting, buffer binding, and API command translation (`DrawIndexed` / `drawIndexedPrimitives`). Modern GPUs execute hundreds of lightweight draws effortlessly in parallel.
- **SetPass Call (PSO State Switch) = The True CPU Render Thread Killer:** Switching Shaders, Shader Variants, Texture Binding Slots, or Blend/ZTest/Cull states stalls command submission, flushes pipeline caches, and re-binds descriptors. **500 Draw Calls / 5 SetPass Calls** runs far faster than **80 Draw Calls / 80 SetPass Calls**.
- **3 Real Mobile TBDR GPU Bottlenecks:**
  1. **Overdraw & Fillrate:** Transparent passes (`ZWrite Off`) render back-to-front with zero self-occlusion; 5 stacked fullscreen smoke/UI layers on 1080p = 10M+ fragment evaluations even in 1 Draw Call.
  2. **LPDDR Memory Bandwidth & Thermal Throttling:** Mobile TBR/TBDR GPUs shade `16x16` / `32x32` tiles in fast **On-Chip SRAM** and want to flush to **External LPDDR DRAM** once per pass. Uncompressed textures, offscreen `RenderTexture`s (minimaps/3D avatars), stray `CopyColor`/`CopyDepth`, and multi-pass post-processing saturate external DRAM -> heat buildup -> OS cuts CPU/GPU clocks 30–50% after 3–5 minutes (60 FPS -> 20 FPS).
  3. **Geometry & Shadow Cascades:** Dense un-LOD'd meshes multiplied by 4 directional Shadow Cascades = 5x vertex transformations per frame.

## 2. Pre-Launch Highest-ROI Action Plan (When GPU Pixel/Bandwidth Bound)

### Action 1: Protect On-Chip Tile Memory
- **Keep Unity 6 Render Graph Enabled:** Enabled by default in Unity 6 URP, Render Graph merges compatible passes into **Native Render Passes** to keep color/depth attachments inside on-chip tile memory; audit with **`Window > Analysis > Render Graph Viewer`** to catch accidental tile load/store flushes.
- Uncheck unused **`Depth Texture`** and **`Opaque Texture`** on `UniversalRenderPipelineAsset` (eliminates full-screen `CopyDepth`/`CopyColor` DRAM roundtrips).
- **MSAA & HDR on Mobile TBDR (Nuance):** Unity 6 URP already defaults `HDR Color Buffer Precision` to **32-bit (`R11G11B10f`)**. On Arm Mali & Apple TBDR GPUs, **4x MSAA on a 32-bit color buffer (LDR or 32-bit HDR)** resolves inline inside on-chip tile memory (`MTLStorageModeMemoryless` on Metal / `LAZILY_ALLOCATED` on Vulkan) and is nearly free for DRAM bandwidth. What actually kills TBDR performance is:
  - **(a) 64-bit HDR (`R16G16B16A16_SFloat`) + 4x MSAA:** Consumes **8× tile storage** vs 32-bit 1× (forces tiny tiles or tile spills and tanks throughput) — never combine 64-bit HDR with 4x MSAA on mobile.
  - **(b) Breaking inline resolve:** Enabling `Opaque Texture` / `CopyColor` or inserting custom mid-frame `Blit`s forces the MSAA attachment to store/load across external LPDDR DRAM instead of resolving inline in tile SRAM.
- Avoid aggressive Static Batching across huge scenes when GPU-bound: it duplicates static mesh vertex buffers in RAM without helping GPU fragment load.

### Action 2: Eliminate Invisible Overdraw & Protect Early-Z
- **Pause 3D World Camera Behind Fullscreen UI:** Use a reference-counted `FullScreenPopupRenderGuard` (`AcquireFullScreenCover` / `ReleaseFullScreenCover` / `ResetAllCovers` in `OnDisable`) so nested fullscreen popups (Shop -> Item Detail) keep the 3D `Camera.enabled = false` until the final cover closes.
- **UI Raycast Blocker Trap:** `GraphicRaycaster` tests `RectTransform` bounds, **not** pixel alpha. Never leave invisible click blockers at `Alpha = 0.01` (forces full-screen alpha blending every frame and breaks culling). Set **`Graphic.color = Color.clear`** (`Alpha = 0`) **AND `CanvasRenderer.cullTransparentMesh = true`** to skip geometry submission completely while still blocking clicks.
- **Trim Opaque `Alpha Test` (`clip()`/`discard`):** Cutout foliage/fences demote Early-Z to Late-Z and disable Mali FPK / Apple HSR culling; tighten mesh silhouettes or use opaque geometry where feasible.

### Action 3: Cap Pixel Load & Preserve UI Sharpness
- Lower `UniversalRenderPipelineAsset.renderScale` to **`0.75–0.85`** (cuts **28%–44%** of shaded 3D pixels with minimal visual loss on 320–460 PPI phone screens). Pair with ASTC compression on standard art (keep Color Grading LUTs and float data textures uncompressed; see `unity-textures-and-atlases`).
- **URP `Render Scale` UI Blur Trap:** `renderScale` applies to **both Base Camera and every Overlay Camera** in a Camera Stack -> **`Screen Space - Camera`** UI downscales and blurs! Only **`Screen Space - Overlay`** (`DrawScreenSpaceUIPass`) draws post-upscale directly to the native backbuffer. Keep crisp HUD text/icons in `Screen Space - Overlay`; display 3D characters inside menus via an isolated local `RenderTexture` + `RawImage`.
- **Quality Tier Switching:** Maintain separate `UniversalRenderPipelineAsset` presets per Quality level and switch via `QualitySettings.SetQualityLevel(index, applyExpensiveChanges: true)` **only at startup or settings changes** (reallocates RenderTextures, MSAA, Shadow Maps). Never mutate shared URP `.asset` properties directly at runtime (dirties assets in Editor/Git).
