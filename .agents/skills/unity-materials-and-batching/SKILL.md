---
name: unity-materials-and-batching
description: >-
  Select Unity 6 URP batching architectures (SRP Batcher, GPU Resident Drawer,
  GPU Instancing, RenderMeshIndirect, Static Batching), prevent Renderer.material
  native leaks and sharedMaterial disk mutations, resolve MaterialPropertyBlock
  SRP Batcher breaks, and drive per-object shader variation including Unity 6.3+
  SetShaderUserValue. Use when optimizing CPU Render Thread batching, fixing
  Static Batching RAM bloat, or implementing per-instance tint/status effects.
---

# Unity 6 Materials, Batching Architectures & Per-Instance Variation

**Static Batching, GPU Instancing, and SRP Batcher are not interchangeable** — enabling all three blindly causes mobile RAM OOMs and broken batches. Match the batching mechanism to the hardware bottleneck, and never clone `Renderer.material` in gameplay loops.

## 1. Batching Strategy Decision Tree (Unity 6 URP)

| Scene Category | Recommended Strategy | Key Hardware Trade-off / Limit |
|---|---|---|
| Repeated identical static/dynamic props (grass, rocks, trees, bullets, `>= 5–10` copies) | **GPU Instancing** (`enableInstancing = true` or `Graphics.RenderMeshInstanced`) | **SRP Batcher takes precedence** over automatic `enableInstancing = true` (ignored on SRP-compatible materials unless SRP Batcher is broken/disabled, or you call `RenderMeshInstanced`/`RenderMeshIndirect`, or use GPU Resident Drawer). **1 master Mesh in VRAM**; manual `RenderMeshInstanced` defaults to **`511` instances/call** (`128 B/inst`) -> **`1,023`** (`64 B/inst`) requires `#pragma instancing_options assumeuniformscaling`; auto instancing caps at `500` (D3D) / **`125`** (OpenGL/Metal); use **`Graphics.RenderMeshIndirect`** for 100k+ |
| Large static/dynamic URP scenes (Unity 6 Forward+/Deferred+, non-GLES) | **GPU Resident Drawer** (`BatchRendererGroup` / BRG) | GPU-driven instancing & occlusion across `MeshRenderer`s; requires **Compute Shaders (excludes OpenGL ES)**, SRP Batcher ON, **`BatchRendererGroup Variants = Keep All`**; incompatible with MPB |
| Heterogeneous static meshes OR **`SkinnedMeshRenderer`** characters in URP | **SRP Batcher** (shared Shader Variant, **no MPB**) | **Does NOT reduce raw Draw Calls** — slashes CPU Render Thread SetPass overhead to microseconds via persistent `UnityPerMaterial`/`UnityPerDraw` VRAM CBUFFERs at **0 RAM cost** |
| Swarm of animated mobs (`SkinnedMeshRenderer` cannot use standard GPU Instancing) | **SRP Batcher** (moderate counts) or **Vertex Animation Textures (VAT)** + GPU Instancing (hundreds+) | Standard GPU Instancing ignores `SkinnedMeshRenderer` even if ticked |
| Legacy Built-in RP unique low-poly static landmarks only | **Static Batching** (cautiously; `< 64,000` verts/batch) | **Duplicates all vertices into Combined Mesh in System RAM** (200×50 KB crates = 10 MB RAM -> mobile OOM); zero runtime transform changes; **avoid on URP repeated props** |

## 2. Per-Instance Visual Variation Decision Matrix (URP / HDRP)

| Scenario | Recommended Approach | Memory & Batching Result |
|---|---|---|
| Finite states (3–10 presets: highlight, hit, frozen) | Swap `renderer.sharedMaterial` among pre-authored `.mat` assets sharing the same Shader Variant | 0 alloc, **100% SRP Batcher**, works on `SkinnedMeshRenderer` |
| Continuous per-frame variation on identical `MeshRenderer` | Reusable `MaterialPropertyBlock` + `Shader.PropertyToID` + `UNITY_INSTANCING_BUFFER` + `enableInstancing` | 0 Material alloc, leaves SRP Batcher -> batches via **GPU Instancing** |
| Continuous variation on varied Meshes or `SkinnedMeshRenderer` | **Unity 6.3+ (`6000.3`):** `SetShaderUserValue(uint)` (`unity_RendererUserValue`); **6.0 LTS:** Vertex Color / UV | 0 alloc, **100% SRP Batcher** |
| Isolated long-lived object only | `renderer.material` with explicit `Destroy(renderer.material)` on teardown | Clones Native Material + extra `UnityPerMaterial` CBUFFER; breaks Static/Dynamic/GPU Instancing (keeps SRP Batcher if Shader Variant unchanged); **ban in spawners** |

## Core Invariants

1. **Copy-on-Access Native Leak:** Reading `renderer.material` clones a `Material (Instance)` on the **C++ Native Heap**; `Destroy(gameObject)` never frees it. Never mutate `renderer.sharedMaterial` properties at runtime either (dirties `.mat` on disk in Editor/Git).
2. **`mpb.Clear()` Detachment Trap:** `mpb.Clear()` leaves `renderer.HasPropertyBlock() == true` (still evicted from SRP Batcher). Always call **`renderer.SetPropertyBlock(null)`** when an effect ends or on object pool release.
3. **GPU Instancing Fallback Requires ALL 3 Conditions:** Once MPB ejects a Renderer from SRP Batcher, GPU Instancing engages **only** when `enableInstancing == true`, shader declares `#pragma multi_compile_instancing` + `UNITY_INSTANCING_BUFFER` (not `UnityPerMaterial`), and Mesh/Material are identical (non-skinned).
4. **SetPass Calls > Draw Calls:** Do not sacrifice mobile RAM to Static Batching just to shrink URP Draw Call numbers; unify Shader Variants to cut **SetPass Calls** (see `unity-mobile-gpu-rendering`).

## References (Load on Demand)

- Static Batching vs GPU Instancing vs SRP Batcher vs Unity 6 GPU Resident Drawer internals, RAM/VRAM cost math, `511`/`1,023`/auto caps, VAT & `RenderMeshIndirect`: [batching-architectures-tradeoffs.md](./references/batching-architectures-tradeoffs.md)
- `Renderer.material` leak, SRP Dual-CBUFFER, `SharedMaterialVariantPool`, `SetPropertyBlock(null)`, & Unity 6.3+ `SetShaderUserValue(uint)` C#/HLSL bit-packing: [material-memory-and-srp-batcher.md](./references/material-memory-and-srp-batcher.md)
