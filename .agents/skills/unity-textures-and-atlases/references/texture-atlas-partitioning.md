# Texture Atlas Batching Mechanics, VRAM Trade-offs & Lifecycle Partitioning

## 1. Why a 2048x2048 Atlas Beats 30 Small Textures

- **Texture Binding State Switch Cost:** Drawing 30 sprites with 30 separate textures forces 30 texture rebinds (`glBindTexture` / `[renderEncoder setFragmentTexture:atIndex:]` / Vulkan Descriptor Set updates) -> pipeline stalls, cache invalidation, **30 Draw Calls**.
- **Mobile TBDR Double Penalty:** Excessive individual draws overflow on-chip parameter buffers during the Binning Pass and trigger premature SRAM tile flushes to external LPDDR RAM -> overheating & thermal throttling.
- **How an Atlas Fixes It:** All 30 sprites share **1 Material and 1 Texture Pointer**, varying only in UV sub-rectangles -> uGUI combines their quads into 1 contiguous Vertex Buffer -> **1 texture bind, 1 batched Draw Call**.

## 2. The VRAM Retention & Addressables Deadlock Trap

GPU VRAM allocates the entire Atlas texture as an indivisible block (assuming `Generate Mip Maps = false` for 2D UI; enabling Mipmaps adds `+33.33%`; `MB` values are binary MiB, `1024^2` B):
- `1024x1024` ASTC 6x6 = `~0.45 MB` | `2048x2048` ASTC 6x6 = `~1.78 MB` (golden standard)
- `2048x2048` RGBA32 = `16.00 MB` | `4096x4096` ASTC 6x6 = `7.11 MB` | `4096x4096` RGBA32 = **`64.00 MB`** (OOM on 2 GB phones).

**Single-Icon Retention Deadlock:** Every `Sprite` holds a hard dependency pointer to its parent Atlas texture. If a lightweight Settings modal uses three 64px icons (`< 50 KB`) packed into a shared Shop/Inventory Atlas, opening Settings loads the entire multi-MB Atlas into VRAM — and closing Shop cannot evict it via `Addressables.Release` while Settings stays alive.

**`Sprite Atlas V2` + Addressables `Include in Build` Trap:** When using Unity 6 `Sprite Atlas V2` with Addressables, **uncheck `Include in Build`** on Addressable Sprite Atlases (and bind via `SpriteAtlasManager.atlasRequested` or explicit Addressables references). Leaving `Include in Build` enabled packs the atlas into both the player build and the Addressables bundle, loading **two duplicate atlas copies in memory**.

## 3. Packaging Strategy Trade-offs

| Metric | Loose Individual Textures | Single Monolithic Atlas (`4096+`) | Lifecycle-Partitioned Atlases |
|---|---|---|---|
| **Draw Calls / State Switches** | Extreme (1 per sprite) | Minimal (1–2) | Balanced (1–3 per screen: Common + Screen) |
| **VRAM Footprint** | Only drawn sprites | Massive (pins whole game UI) | Optimal (loads on open, evicts on close) |
| **Retention / Live-Ops Risk** | Zero retention; fragmented I/O | Critical (1 icon pins everything; hard patching) | Minimal; clean Addressables feature boundaries |
| **Best Fit** | Remote dynamic user avatars (`RawImage`) | Throwaway prototypes / hyper-casual | Commercial mid-core & Live-Ops mobile games |

## 4. Automated Utilization Auditing (`AtlasBudgetAuditor`)

Verify atlas hygiene in pure C# EditMode CI tests:
- Sum pixel area across **distinct unique sprites** used on a screen (avoid inflating area when one icon repeats across inventory slots).
- Compute `UtilizationRatio = distinctUsedPixels / (atlasWidth * atlasHeight)`.
- Flag `HasRetentionRisk` when `UtilizationRatio < 0.15` (15%) -> migrate those stray sprites to `Global_Common_Atlas` or split into a dedicated screen atlas.
