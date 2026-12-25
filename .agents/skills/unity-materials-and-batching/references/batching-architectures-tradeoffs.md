# Static Batching, GPU Instancing, SRP Batcher & GPU Resident Drawer: Internals & Trade-offs

Static Batching, GPU Instancing, SRP Batcher, and Unity 6's GPU Resident Drawer target **different hardware bottlenecks** (CPU Draw Calls via RAM, repeated identical geometry via GPU matrix buffers, CPU Render Thread state-switch latency via persistent VRAM CBUFFERs, and GPU-driven BRG instancing). Never toggle all mechanisms indiscriminately on mobile.

## 1. Static Batching (CPU Draw Calls Paid in System RAM)

- **Mechanics:** At build/scene load, Unity transforms vertices of all `Batching Static` GameObjects sharing a Material into world space and merges them into a single **Combined Mesh** in System RAM & GPU VRAM, issuing 1 Draw Call.
- **Hidden Strength vs. DCC Merge:** Unlike manually combining meshes in Blender/Maya, Unity preserves per-object **Frustum Culling** by keeping individual bounding boxes and rendering only visible submesh index ranges.
- **Fatal Mobile Traps:**
  - **System RAM Multiplication:** 200 identical `50 KB` wooden crates -> `200 × 50 KB = 10 MB` RAM duplicated into the Combined Mesh (1,000 grass/rock meshes -> tens of MBs -> mobile OOM).
  - **64,000-Vertex Hard Split:** Batches exceeding 64k vertices split into multiple draw calls to stay compatible with 16-bit mobile index buffers.
  - **Frozen Transforms:** World-space baked vertices cannot move, rotate, or scale at runtime.
- **Unity 6 URP Rule:** Do **not** statically batch repeated props (`>= 5–10` copies -> use GPU Instancing), and do **not** statically batch heterogeneous static geometry in URP merely to shrink Draw Call counts when SRP Batcher already handles them in microseconds with zero RAM duplication.

## 2. GPU Instancing (1 Master Mesh + Compact Matrix Buffer)

- **Mechanics:** Keeps **1 master Mesh copy in GPU VRAM**. The CPU uploads only a compact transform buffer (`128 bytes/instance` by default for both `objectToWorld` + `worldToObject`, or **`64 bytes/instance`** when the shader declares `#pragma instancing_options assumeuniformscaling`) + optional per-instance shader properties; the GPU renders all instances in 1 Draw Call via `SV_InstanceID`.
  - *Memory math:* 1,000 copies of a 500-vertex (`32 B` stride) mesh = **16 MB** with Static Batching vs **64–128 KB** matrix buffer (`> 125–250×` less RAM) with GPU Instancing, plus full per-frame dynamic Transform movement!
- **Hard Technical Boundaries:**
  1. **SRP Batcher Precedence:** On SRP Batcher-compatible materials without MPB, **SRP Batcher takes precedence** and ignores `enableInstancing = true` (automatic GPU Instancing only engages if SRP Batcher is disabled/broken, or bypass it via `RenderMeshInstanced`/`RenderMeshIndirect` or GPU Resident Drawer).
  2. **No Native `SkinnedMeshRenderer` Support:** Ticking `Enable GPU Instancing` on an animated character's material batches nothing. For 100–500+ animated swarms, bake animations into **Vertex Animation Textures (VAT)** rendered on static `MeshRenderer`s.
  3. **Strictly Identical Mesh & Material:** Cannot batch different meshes together.
  4. **Instance-per-Call Caps (Manual vs. Automatic):**
     - **Manual (`Graphics.RenderMeshInstanced` / `DrawMeshInstanced`):** Defaults to **`511` instances/call** (`128 B/instance`: both `objectToWorld` and `worldToObject`). Reaching **`1,023` instances/call** (`64 B/instance`) requires **`#pragma instancing_options assumeuniformscaling`** in the shader. Pass fixed max-length arrays (`511` or `1023`) to `MPB.SetFloatArray` (locks length on first call), guard `SystemInfo.supportsInstancing && mat.enableInstancing`, and pass `camera: _targetCamera`.
     - **Automatic (`enableInstancing = true`):** Defaults to `maxcount = 500` on Direct3D and divides by 4 (**`125` instances/batch**) on **OpenGL / Metal**.
  5. **GPU-Driven Scale (Unity 6):** For tens/hundreds of thousands of instances (foliage, crowds), use **`Graphics.RenderMeshIndirect`** (Unity 6 replacement for `DrawMeshInstancedIndirect`) reading transforms directly from a `GraphicsBuffer` / `ComputeBuffer`.

## 3. SRP Batcher (Zero-RAM CPU Render Thread Accelerator)

- **Mechanics:** Does **NOT** merge meshes and does **NOT** reduce raw Draw Call counts in Frame Debugger. Instead, it keeps persistent GPU VRAM Constant Buffers (`UnityPerMaterial` + `UnityPerDraw`) so switching between different Materials sharing the **exact same Shader Variant** only bumps a VRAM offset pointer on the CPU Render Thread (cutting per-draw CPU prep from ~0.1 ms down to microseconds).
- **Major Advantages:**
  - Works across **completely different Meshes** AND **completely different Materials** (zero need to fear 20 distinct `.mat` assets in URP if they share a Shader Variant!).
  - **Natively supports `SkinnedMeshRenderer`** (zero VAT required for normal character counts).
  - **Zero System RAM vertex duplication** and full dynamic Transform support.
- **Silent Killer:** Attaching a `MaterialPropertyBlock` to a Renderer overrides `UnityPerMaterial` per-draw and immediately evicts it from the SRP Batch into the slow Non-SRP fallback path.

## 4. Unity 6 GPU Resident Drawer (`BatchRendererGroup`)

- **Mechanics:** Automatically routes eligible `MeshRenderer`s through **`BatchRendererGroup` (BRG)** with GPU-driven instancing (and optional GPU Occlusion Culling), cutting both CPU Render Thread work and Draw Calls across large scenes without manual `RenderMeshIndirect` scripts.
- **Strict Requirements & Limits:**
  - **URP Rendering Path:** Requires **Forward+** or **Deferred+** (not standard Forward).
  - **Hardware:** Requires **Compute Shaders** — **excludes OpenGL ES** (needs Vulkan / Metal / D3D11+ / D3D12).
  - **Project Settings:** Requires **SRP Batcher enabled** and `Project Settings > Graphics > Shader Stripping > BatchRendererGroup Variants` set to **`Keep All`**.
  - **Incompatibilities:** Incompatible with `MaterialPropertyBlock` (MPB falls back out of BRG), non-DOTS-instanced custom shaders, and `SkinnedMeshRenderer`.

## 5. Hardware Trade-off Matrix

| Metric | Static Batching | GPU Instancing | SRP Batcher | GPU Resident Drawer (BRG) |
|---|---|---|---|---|
| **Target Bottleneck** | Raw Draw Calls | Repeated identical Mesh draws | CPU Render Thread SetPass / state setup | Large-scene CPU + Draw Calls (GPU-driven) |
| **Draw Call Count** | Drops to 1 per 64k-vert batch | Manual: `<= 511` (`1,023` w/ `assumeuniformscaling`); Auto: `500` D3D / `125` GL·Metal; `1` Indirect | Unchanged (raw draws stay visible) | Drops sharply via BRG GPU instancing |
| **System RAM Cost** | **High** (duplicates all vertices) | Negligible (`64–128 B` / instance) | **Zero** | Low (GPU-resident instance buffers) |
| **Dynamic Transforms** | None | Full | Full | Full |
| **`SkinnedMeshRenderer`** | No | No (requires VAT) | **Yes (native)** | No |
| **Mesh / Material Rules** | Different meshes, **same Material** | **Same Mesh**, **same Material** | **Different Meshes & Materials**, same **Shader Variant** | DOTS-instanced `MeshRenderer`s (URP Forward+/Deferred+) |
| **Primary Risk** | Mobile RAM OOM | Ignored under SRP Batcher unless bypassed; GL/Metal auto cap `125` | Silently broken by `MaterialPropertyBlock` | No OpenGL ES (needs Compute Shaders); incompatible with MPB; needs `BRG Variants = Keep All` |
