# Scaling Enemy Health Bars: uGUI Canvas Partitioning vs. GPU Instancing

## 1. Why Default uGUI Breaks at 100+ Enemies

- **Trap 1 — Per-Enemy `World Space` Canvas:** Every `Canvas` is an isolated batch boundary; 200 enemies = 200+ separate Draw Calls & `BuildBatch` passes. Default `GraphicRaycaster` + `Raycast Target = true` on every `Image` forces `EventSystem` to test 200 non-interactive bars on every touch/pointer event.
- **Trap 2 — All 200 Bars on One Shared HUD Canvas:** Writing `Image.fillAmount` triggers `SetVerticesDirty()` (`OnPopulateMesh()`); updating `RectTransform.anchoredPosition` dirties native C++ Canvas transform state -> `Canvas.BuildBatch` rebatches all 200 bars **plus** all static HUD frames 60x/sec.

## 2. Tier 2 Pattern (30–80 Enemies — Stay Inside uGUI)

Retain uGUI features (debuff icons, delayed white-bar trails, crisp labels) safely:
1. **Isolate `Canvas_EnemyHP`:** Dedicated `Screen Space - Overlay` Root Canvas, **remove `GraphicRaycaster`**, disable `Raycast Target` on all graphics.
2. **Pool & Hide Full/Offscreen Bars (`EnemyHealthBarPoolCoordinator`):**
   - Display **only** when `IsInViewport && MaxHp > 0 && CurrentHp > 0 && CurrentHp < MaxHp`.
   - Use pre-allocated reusable buffers (`_inactivePool`, `_activeSlots`, `_staleEnemyIds`, `_pendingNewIndices`, `_seenThisFrame`) -> **0 B GC/frame**.
   - **Same-Frame Recycling Order:** (1) Update surviving active slots & queue new visible damaged IDs -> (2) **Release dead/full/offscreen slots first** -> (3) Pop recycled slots for newly damaged enemies (avoids unnecessary instantiations when one enemy dies and another takes damage on the same frame).
3. **Epsilon Dirty Checks:** Skip `SetFillNormalized` when `Abs(last - cur) < fillEpsilon` (e.g., `0.005f`) and skip `SetScreenPosition` when `(last - cur).sqrMagnitude < posEpsilon^2` (e.g., `0.5px`).
4. **Simple Rect Bars:** Adjust `localScale.x` instead of `Image.Type.Filled` (`fillAmount`) to skip `OnPopulateMesh()` C# vertex regeneration (position changes still rebatch within the isolated `Canvas_EnemyHP`).

## 3. Tier 3 Pattern (100–300+ Enemies — Quad + Custom Shader + GPU Instancing)

Exit uGUI completely for swarm/RTS counts to achieve **1 Draw Call per 1,023 health bars** and **0 Canvas Rebuilds / Rebatches**:

### Four Critical Low-Level Constraints
1. **511 vs. 1,023-Instance Cap per Call:** `Graphics.DrawMeshInstanced` / `Graphics.RenderMeshInstanced` defaults to **`511` instances/call** (`128 B/instance`: both `objectToWorld` + `worldToObject`). Reaching **`1,023` instances/call** (`64 B/instance`) requires **`#pragma instancing_options assumeuniformscaling`** in the shader; passing `count > 1023` throws **`ArgumentOutOfRangeException`**. Pre-allocate `Matrix4x4[1023]` + `float[1023]` (with `assumeuniformscaling`, or `[511]` without) and flush cleanly in chunks (`InstancedHealthBarBatcher`).
2. **MPB Fixed-Length Array Lock & CPU Frustum Culling:**
   - `MaterialPropertyBlock.SetFloatArray` locks a property's array length on its **first assignment** — always pass the fixed `1023`-length `_fillBuffer` so later larger batches are never silently truncated!
   - `DrawMeshInstanced` computes one combined AABB per batch (no per-instance culling), so filter `IsVisible` & `CurrentHp < MaxHp` on CPU before packing matrices.
3. **URP Instanced Shader Setup:** Define **both `#pragma multi_compile_instancing` AND `#pragma instancing_options assumeuniformscaling`** (required for `1,023` bars/call instead of `511`), and declare `_Fill` inside `UNITY_INSTANCING_BUFFER_START/END` — **do NOT duplicate `_Fill` inside `CBUFFER_START(UnityPerMaterial)`**. Guard runtime calls with `if (!SystemInfo.supportsInstancing || !material.enableInstancing) return;`.
4. **Billboard Quad Normal & Target Camera Scoping:**
   - Compute shared camera billboard basis (`right`, `up`, `forward` scaled by `_barScale`) once per frame and pack directly into `Matrix4x4` (no `Matrix4x4.TRS` per unit).
   - Unity's built-in Quad faces `-Z`; custom Blender/Maya quads facing `+Z` need a 180-degree yaw offset to prevent backface culling.
   - Always pass `camera: _targetCamera` so health bars never bleed into minimap or reflection cameras.

## 4. Hybrid Production Pattern
Use **Tier 3 GPU Instancing** for 200+ swarm enemies needing clean fill bars, and a dedicated **uGUI `Canvas_BossHUD`** for 1–2 bosses needing layered shields, status icons, and typography.
