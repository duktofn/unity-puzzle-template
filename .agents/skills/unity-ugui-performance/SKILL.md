---
name: unity-ugui-performance
description: >-
  Optimize Unity 6 uGUI runtime CPU and GPU performance: separate C# Rebuild
  (LayoutRebuilder / OnPopulateMesh) from C++ Rebatch (Canvas.BuildBatch),
  partition Sub-Canvases by update frequency, avoid Root vs Sub-Canvas visibility
  traps, eliminate invisible UI overdraw, and scale enemy health bars from uGUI
  pooling to Quad + Custom Shader GPU Instancing. Use when Canvas.BuildBatch or
  SendWillRenderCanvases spikes, toggling heavy panels lags, or rendering 50-300+
  world/enemy health bars.
---

# Unity 6 uGUI Performance & World-Space Bars at Scale

Every `Canvas` is a **hard C++ mesh-batching boundary**: dirtying 1 ticking text forces `Canvas.BuildBatch` to re-sort and merge all 150 idle items on that Canvas, yet splitting too many Sub-Canvases multiplies Draw Calls.

## 1. Canvas Rebuild vs. Rebatch & Hierarchy Rules

1. **Diagnose Both Runtimes Separately:** Compare C# **`Canvas.SendWillRenderCanvases`** (`LayoutRebuilder` + `Graphic.Rebuild` / `OnPopulateMesh`) against native C++ **`Canvas.BuildBatch`** (`UGUI.Rendering.UpdateBatches`) on a target-device Development Build. Unchanged static `Image`s do **not** regenerate meshes — they get dragged into C++ Rebatch.
2. **Split Sub-Canvases by Update Frequency, Never Item Count:**
   - Isolate continuously changing HUD elements (timers, score, active HP bars) into 1–2 dynamic Sub-Canvases (keep total Sub-Canvases bounded, e.g., `<= 12/screen`; never put a Sub-Canvas on every row of a 50+ ScrollRect).
   - Strip `GraphicRaycaster` from display-only Sub-Canvases; keep `GraphicRaycaster` on interactive Sub-Canvases.
3. **Break Layout Cascades & Redundant Dirtying:**
   - Remove `ContentSizeFitter` and `LayoutGroup` from ticking counters; lock widths with TextMeshPro `<mspace>` tags; disable `Auto Size` (`enableAutoSizing`) on dynamic text.
   - Always gate `TMP_Text.SetText()` with change checks (e.g., whole-second `HudTimerUpdateGate`) — unlike `.text`, `SetText()` unconditionally calls `SetVerticesDirty()` + `SetLayoutDirty()`.
4. **Root Canvas vs. Nested Sub-Canvas Toggling Trap:**
   - On an **independent Root Canvas** (`canvas.isRootCanvas == true`): toggle **`rootCanvas.enabled = false` AND `raycaster.enabled = false`** together to avoid `SetActive` mesh destruction spikes on heavy panels (Inventory/Shop).
   - On a **nested Sub-Canvas**: **NEVER** set `subCanvas.enabled = false` — child `Graphic`s run `CacheCanvas()`, re-attach to the parent Root Canvas, stay visible, and dirty parent batches! Use `gameObject.SetActive(false)` instead.
5. **Zero-Overdraw Raycast Blockers, `CanvasGroup.alpha = 0` & URP Render Scale:**
   - For invisible click blockers, use a **`NonDrawingGraphic`** (`Graphic` subclass overriding `OnPopulateMesh => vh.Clear()`, zero vertices) OR **`Graphic.color = Color.clear` + `CanvasRenderer.cullTransparentMesh = true`** (**NEVER `Alpha = 0.01`**).
   - **`CanvasGroup.alpha = 0` Nuance:** Only skips GPU submission for children with **`CanvasRenderer.cullTransparentMesh = true`**; elements still remain in layout/hierarchy (unlike `rootCanvas.enabled = false`).
   - Keep crisp HUD text on **`Screen Space - Overlay`** whenever lowering URP `Render Scale` (`Screen Space - Camera` UI blurs!).

## 2. Scaling Enemy Health Bars (3-Tier Decision Matrix)

| Active Enemies | Architecture | Core Rules |
|---|---|---|
| **< 20** | Per-Prefab **World Space Canvas** | Remove `GraphicRaycaster`, uncheck `Raycast Target` on all `Image`/`TMP`, no `LayoutGroup`, pack into 1 Sprite Atlas |
| **30–80** | Dedicated **`Canvas_EnemyHP` (`Screen Space - Overlay`) + Pool** | Isolate from static HUD, no `GraphicRaycaster`, show **only** `IsInViewport && currentHp < maxHp`, release dead/full slots **before** acquiring new ones, centralized manager with epsilon dirty-checks (`fill` & `sqrMagnitude` pos), prefer `localScale.x` over `Image.Type.Filled` for flat bars |
| **100–300+** | **Exit uGUI -> Quad + Custom Instanced Shader** (`Graphics.RenderMeshInstanced` / `DrawMeshInstanced`) | **1 Draw Call per 1,023 bars** (requires **`#pragma instancing_options assumeuniformscaling`** alongside `#pragma multi_compile_instancing` — without it Unity caps at **`511`**; `count > 1023` throws `ArgumentOutOfRangeException`), 0 Rebuild/Rebatch; chunk at cap, pass fixed `1023`-length `_fillBuffer` to `MPB.SetFloatArray`, CPU frustum cull, pass `camera: _targetCamera`. Pair with dedicated uGUI `Canvas_BossHUD` for 1–2 bosses |

## Related Skills

- UI code architecture (Polling -> Push Events -> MVP -> Reactive): `unity-ui-architecture`
- Zero-alloc `TMP_Text.SetText` & lookup tables: `unity-csharp-zero-alloc`
- Lifecycle-partitioned Sprite Atlases & ASTC 4x4 for crisp UI: `unity-textures-and-atlases`

## References (Load on Demand)

- C# Rebuild vs C++ Rebatch internals, `LayoutGroup`/`ContentSizeFitter` cascades, Root vs Sub-Canvas `enabled` trap, `NonDrawingGraphic`, `CanvasGroup.alpha = 0`, `HudTimerUpdateGate` & `CanvasHierarchyAuditor`: [canvas-rebuild-and-rebatch.md](./references/canvas-rebuild-and-rebatch.md)
- 3-Tier Enemy Health Bars (World Space -> Pooled Overlay + Epsilon -> Quad GPU Instancing `511`/`1,023` cap with `assumeuniformscaling`, MPB array lock, `-Z` billboard normal, hybrid boss setup): [enemy-health-bars-at-scale.md](./references/enemy-health-bars-at-scale.md)
