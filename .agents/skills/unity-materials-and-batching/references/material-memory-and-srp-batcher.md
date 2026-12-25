# Renderer Material Memory, MaterialPropertyBlock & SRP Batcher

## 1. `Renderer.material` vs. `Renderer.sharedMaterial`

- **`Renderer.material` (Copy-on-Access):** On first read, C++ checks if the `Renderer` still points to the shared `.mat` asset; if so, it silently allocates a cloned `Material (Instance)` on the **C++ Native Heap**.
  - **Native Leak:** `Destroy(gameObject)` destroys GameObject/Transform/Renderer but **does NOT destroy** the cloned `Material (Instance)`. It leaks on Native Heap until explicit `Destroy(renderer.material)` or scene-unload `Resources.UnloadUnusedAssets()` (fatal OOM in endless/single-scene games).
  - **Batching & CBUFFER Impact:** Each clone gets a unique Native ID -> breaks **Static Batching, Dynamic Batching, and GPU Instancing** (all require a shared Material instance) and allocates an extra `UnityPerMaterial` CBUFFER. It does **not** break **SRP Batcher** as long as the cloned material keeps the exact same Shader Variant — yet it must still be banned in spawners due to Native Memory Leaks and CBUFFER bloat.
- **`Renderer.sharedMaterial`:** Returns direct reference to the `.mat` asset (0 alloc, preserves batching).
  - **Mutation Trap:** Never mutate properties (`sharedMaterial.color = ...`) at runtime — affects every object using that Material AND marks the `.mat` file **dirty on disk in Unity Editor**, persisting edits into Git after Play Mode.

## 2. Why `MaterialPropertyBlock` (MPB) Breaks SRP Batcher

SRP Batcher splits persistent GPU VRAM Constant Buffers into:
1. **`UnityPerMaterial`:** Material-level static properties (`_BaseColor`, `_Smoothness`, `_Metallic`, tiling/offset) uploaded once; CPU Render Thread only swaps VRAM offsets across different Materials sharing the same Shader Variant.
2. **`UnityPerDraw`:** Per-renderer data (`unity_ObjectToWorld`, `unity_WorldToObject`, Lightmap/Probe coefficients, and Unity 6.3+ `unity_RendererUserValue`).

**The Conflict:** Standard URP shaders (`URP/Lit`) declare `_BaseColor` inside `CBUFFER_START(UnityPerMaterial)`. Attaching an MPB forces a `UnityPerMaterial` field to vary per-draw, invalidating the persistent VRAM offset -> URP ejects the Renderer into **Non-SRP Fallback** (Frame Debugger reason: `"MaterialPropertyBlock is used"`).

### SRP Batcher vs. GPU Instancing Precedence
- Without MPB, **SRP Batcher takes precedence** over `Enable GPU Instancing`.
- Once MPB ejects the Renderer from SRP Batcher, GPU Instancing **only** engages if **ALL 3** conditions hold simultaneously:
  1. `material.enableInstancing == true`
  2. Shader defines `#pragma multi_compile_instancing` and places overridden properties inside `UNITY_INSTANCING_BUFFER_START/END` (not `UnityPerMaterial`)
  3. Identical Mesh & Material (not a standard `SkinnedMeshRenderer` without VAT).
- Missing any condition drops the Renderer to a slow Non-SRP, Non-Instanced draw call.

### 0-GC MPB Pattern & Detachment Trap
- Cache property IDs once (`private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");`) and reuse a single `MaterialPropertyBlock` instance (`GetPropertyBlock` -> `SetColor` -> `SetPropertyBlock`).
- **`mpb.Clear()` vs. `SetPropertyBlock(null)` Trap:** `mpb.Clear()` only empties the C# dictionary (`mpb.isEmpty == true`); it does **not** detach the block from the C++ `Renderer` (`renderer.HasPropertyBlock()` stays `true` -> stays evicted from SRP Batcher). **Always call `renderer.SetPropertyBlock(null)`** when an effect finishes or when returning an object to an Object Pool.

## 3. Production SRP-Safe Alternatives

### Option A: `SharedMaterialVariantPool` (Finite Visual States — 3 to 10 Presets)
- Pre-author `.mat` presets (Default, Highlighted, Damaged, Frozen) sharing the **same Shader Variant**.
- Swap `renderer.sharedMaterial` by state (and strip any stale block via `if (renderer.HasPropertyBlock()) renderer.SetPropertyBlock(null);`).
- Zero Material clones, **100% SRP Batcher**, works natively on `SkinnedMeshRenderer`.

### Option B: Unity 6.3+ (`6000.3`) `SetShaderUserValue(uint)` (Continuous Tint/Intensity)
*(Not available in Unity 6.0 LTS `6000.0` — use Vertex Color / UV channels on 6.0 LTS.)*
Passes a 32-bit `uint` directly through `UnityPerDraw` while staying **100% inside SRP Batcher**. **API Location:** `SetShaderUserValue(uint)` is **NOT** declared on base class `Renderer` — call it on concrete subclasses (`MeshRenderer`, `SkinnedMeshRenderer`, `SpriteShapeRenderer`, `TilemapRenderer`) or via `SpriteRendererDataAccessExtensions.SetShaderUserValue(spriteRenderer, uint)`:

```csharp
// Pack 24-bit sRGB Color32 + 8-bit normalized intensity into one uint
public static uint PackColorAndIntensity(Color32 c, float intensity01)
{
    float clamped = float.IsNaN(intensity01) ? 0f : Mathf.Clamp01(intensity01);
    byte intensityByte = (byte)Mathf.RoundToInt(clamped * 255f);
    return (uint)c.r | ((uint)c.g << 8) | ((uint)c.b << 16) | ((uint)intensityByte << 24);
}
// Apply on concrete renderer subclass (NOT base Renderer):
// MeshRenderer meshRenderer = ...; // or SkinnedMeshRenderer / SpriteShapeRenderer / TilemapRenderer
// meshRenderer.SetShaderUserValue(PackColorAndIntensity(tint, hitFlashAmount));
// For SpriteRenderer (in UnityEngine.U2D):
// SpriteRendererDataAccessExtensions.SetShaderUserValue(spriteRenderer, PackColorAndIntensity(tint, hitFlashAmount));
```

```hlsl
// Custom HLSL / Shader Graph Custom Function (reads UnityPerDraw without touching UnityPerMaterial)
// Note: In Linear Color Space (URP default), convert Color32 sRGB via SRGBToLinear() from Core.hlsl!
uint packed = unity_RendererUserValue;
float3 srgbTint = float3(
    (float)(packed & 0xFF),
    (float)((packed >> 8) & 0xFF),
    (float)((packed >> 16) & 0xFF)
) * (1.0 / 255.0);
float3 linearTint = SRGBToLinear(srgbTint);
float effectIntensity = (float)((packed >> 24) & 0xFF) * (1.0 / 255.0);
```

- **Caveats:** Runtime-only (not serialized into scenes/prefabs); evaluates to `0` under Built-in RP and during lightmap/light probe baking.
