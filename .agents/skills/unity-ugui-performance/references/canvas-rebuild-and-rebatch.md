# uGUI Canvas Rebuild (C#) vs. Rebatch (C++) & Safe Panel Toggling

## 1. Two-Runtime Pipeline Internals

Updating a `Text`, `TMP_Text`, or `RectTransform` queues dirty flags (`SetVerticesDirty`, `SetLayoutDirty`, `SetMaterialDirty`) in `CanvasUpdateRegistry` for end-of-frame execution:

1. **Stage 1 — C# Rebuild (`Canvas.SendWillRenderCanvases` -> `CanvasUpdateRegistry.PerformUpdate`):**
   - **Layout Rebuild (`CanvasUpdate.Layout`):** Runs `LayoutRebuilder` only on elements with an `ILayoutController` (`Horizontal/Vertical/GridLayoutGroup`, `ContentSizeFitter`). Standalone text returns early; text under a `LayoutGroup` walks up ancestors containing `ILayoutGroup` to recalculate parent & sibling rects.
   - **Graphic Rebuild (`CanvasUpdate.PreRender`):** Only dirty graphics run `ICanvasElement.Rebuild` (`OnPopulateMesh` / TMP mesh gen) and upload to `CanvasRenderer`. Unchanged static `Image`s do **not** rebuild meshes. Dynamic TMP with **`enableAutoSizing == true`** iterates multiple font sizes and spikes Rebuild time.
2. **Stage 2 — C++ Native Rebatch (`Canvas.BuildBatch` / `UGUI.Rendering.UpdateBatches`):**
   - Each `Canvas` collects meshes from all child `CanvasRenderer`s down to the next nested `Canvas`, sorts by hierarchy depth, Material, and Texture, and merges compatible quads.
   - Dirtying **a single `CanvasRenderer`** (mesh, vertex color, active state, or `RectTransform` position) marks the entire owning `Canvas` dirty -> C++ re-sorts and re-merges all 150 elements on that Canvas!

## 2. Critical Traps & Safeguards

### Trap A: Ungated `TMP_Text.SetText()` & Layout Cascades
- `timerText.text = $"{m:00}:{s:00}"` skips `SetVerticesDirty` when equal, but allocates a string + boxes every frame.
- `timerText.SetText("{0:00}:{1:00}", m, s)` eliminates GC, **but skips equality checks** and unconditionally calls `SetVerticesDirty()` + `SetLayoutDirty()` every frame -> triggers `Canvas.BuildBatch` at 60 FPS!
- **Fix:** Gate updates in pure C# (e.g., `HudTimerUpdateGate` firing only when `wholeSeconds != _lastDisplayedSeconds`), remove `ContentSizeFitter`/`LayoutGroup` from ticking text, and use TMP `<mspace>` tags to keep digit widths constant.

### Trap B: `canvas.enabled = false` on a Nested Sub-Canvas
- Toggling heavy panels with `SetActive(false/true)` triggers `Graphic.OnDisable()`, destroying `CanvasRenderer` meshes and causing a Rebuild+Rebatch spike on reopen.
- **Root Canvas Only (`canvas.isRootCanvas == true`):** Set **`rootCanvas.enabled = false` AND `graphicRaycaster.enabled = false`** together. Disabling `rootCanvas.enabled` already unregisters child `Graphic`s from `GraphicRegistry` so `GraphicRaycaster.Raycast()` early-exits in **O(1)**, while also disabling `graphicRaycaster.enabled = false` remains good hygiene to unregister from `RaycasterManager` and skip even the `EventSystem` callback.
- **Nested Sub-Canvas (`!canvas.isRootCanvas`):** Setting `subCanvas.enabled = false` triggers `OnCanvasHierarchyChanged` -> child `Graphic`s run `CacheCanvas()`, walk up to the first active ancestor `Canvas`, **re-attach to the parent Root Canvas**, stay visible on screen, and dirty parent batches! Fall back to `gameObject.SetActive(false)` for nested Sub-Canvases.

### Trap C: Invisible Overdraw (`NonDrawingGraphic` & `CanvasGroup.alpha = 0`)
- **`NonDrawingGraphic` (Zero-Vertex Raycast Blocker):** Subclass `UnityEngine.UI.Graphic` and override `protected override void OnPopulateMesh(VertexHelper vh) => vh.Clear();` so click blockers submit zero geometry without relying on `cullTransparentMesh` (alternative: `Graphic.color = Color.clear` + `CanvasRenderer.cullTransparentMesh = true`; never use `Alpha = 0.01`).
- **`CanvasGroup.alpha = 0` Nuance:** Setting `alpha = 0` only skips GPU mesh submission on child graphics that have **`CanvasRenderer.cullTransparentMesh = true`**; all child GameObjects still stay registered in the Canvas hierarchy and layout passes (also set `blocksRaycasts = false` / `interactable = false` if hiding).

## 3. UI Organization Trade-off Matrix

| Strategy | Gain | Trade-off | Best Fit |
|---|---|---|---|
| **Single Root Canvas** | Minimum Draw Calls & SetPass | 1 dirty element rebatches entire screen | Static screens (Credits, Settings, alerts) |
| **1–2 Dynamic Sub-Canvases** | Isolates `BuildBatch` to 2–5 moving items | +few Draw Calls; interactive Sub-Canvas needs own `GraphicRaycaster` | Combat HUD (timers, score, player HP) |
| **Per-Row Sub-Canvas (50+ ScrollRect)** | Per-row batch isolation | Draw Calls & SetPass multiply per visible row -> CPU Render Thread bottleneck | Only tiny grids of heavy animating cards |
| **`rootCanvas.enabled` + `raycaster.enabled`** | Preserves meshes, instant zero-spike reopen | Keeps GameObjects in memory; **unsafe on nested Sub-Canvases** | Heavy Inventory, Skill Tree, Shop panels |

## 4. Automated Hierarchy Audit Checks (`CanvasHierarchyAuditor`)
Flag in Editor/CI validation:
1. `MonolithicDynamicRebatch`: `DynamicGraphicCount > 0 && StaticGraphicCount >= 40` on the same Canvas.
2. `LayoutCascadeOnDynamicText`: dynamic text under `LayoutGroup` or carrying `ContentSizeFitter`.
3. `RedundantGraphicRaycaster`: `GraphicRaycaster` present with zero interactive buttons/toggles.
4. `MissingGraphicRaycasterForButtons`: interactive elements on a Root/Sub-Canvas without its own `GraphicRaycaster`.
5. `SubCanvasOverSplitting`: `ChildSubCanvasCount > 12` on one screen.
