---
name: unity-textures-and-atlases
description: >-
  Configure Unity 6 mobile texture compression (ASTC block footprints) and
  lifecycle-partitioned Sprite/Texture Atlases to minimize VRAM, LPDDR memory
  bandwidth, thermal throttling, and Draw Calls without Memory Retention Traps.
  Use when choosing ASTC 4x4 vs 5x5 vs 6x6 vs 8x8, fixing UI/normal-map artifacts,
  debugging 2D UI Mipmap bloat, or structuring Sprite Atlases for Addressables.
---

# Unity 6 Mobile Texture Compression (ASTC) & Atlas Partitioning

Textures drive **60–80%** of mobile build size and most GPU VRAM + LPDDR memory bus traffic. Never treat PNG/JPEG disk size as VRAM cost, and never apply a single global compression or monolithic atlas preset indiscriminately.

## 1. ASTC Block Footprint Routing (Fixed 128-Bit / 16-Byte Block Law)

Every ASTC block occupies **exactly 128 bits (16 bytes)** in VRAM (`bpp = 128 / (W * H)`), enabling `O(1)` hardware on-the-fly decoding directly from compressed VRAM without CPU decompression:

| Asset Role | Recommended Format | Bitrate / 2K VRAM (No Mips / +Mips) | Why |
|---|---|---|---|
| **Crisp UI Icons, Font Atlases, Pixel Art** | **ASTC 4x4** (or **RGBA32** for tiny `<= 256px` icons) | `8.00 bpp` (`4.00 MB` / `5.33 MB`) | Prevents edge bleeding & ringing halos on high-contrast glyphs |
| **UI Smooth Gradients, Skyboxes** | **ASTC 4x4 + export dithering** | `8.00 bpp` | Prevents visible color banding from 128-bit quantization |
| **Normal Maps** (`Texture Type: Normal Map`) | **ASTC 4x4 or 5x5** | `5.12–8.00 bpp` (`2.56–4.00 MB`) | Preserves dual-channel `(X,Y)` vector precision; prevents mottled specular noise |
| **3D Albedo, Character, Environment** | **ASTC 6x6** *(Mobile Sweet Spot)* | `3.56 bpp` (`1.78 MB` / `2.37 MB`) | Cuts VRAM & TBDR bus traffic **55% vs 4x4**; loss masked by 320–460 PPI phone displays |
| **Soft VFX, Smoke, Roughness / Metallic / AO Masks** | **ASTC 8x8 or 10x10** | `1.28–2.00 bpp` (`0.64–1.00 MB`) | Low visual frequency tolerates `1–2 bpp`, slashing bandwidth |
| **Color Grading LUTs, Float Data Textures** | **Uncompressed** (`RGBA32` / `RGBAHalf`) | `32+ bpp` | Exact numerical precision required |

**2D UI Mipmap Rule:** Always set **`Generate Mip Maps = false`** on 2D Canvas UI sprites & UI atlases — Mipmaps are redundant at 1:1 UI scale and inflate VRAM by **`+33.3%`**. *(Note: Table `MB` values are binary MiB, `1024^2` bytes.)*

**Import Traps (Unity 6 Mobile):**
- **`Read/Write Enabled` (`Texture.isReadable`):** Keep **OFF** unless CPU pixel readback is required — leaving it ON keeps a full CPU RAM copy alongside GPU VRAM (**doubles total memory**).
- **`Crunch Compression`:** Unsupported for ASTC (DXT/ETC2 only) and shrinks **disk/download size only** — it does **NOT** reduce runtime VRAM.

## 2. Lifecycle-Driven Texture Atlas Partitioning

Packing 30 loose icons into a `2048x2048` Atlas collapses 30 texture binds / Draw Calls into **1 batched Draw Call** (sprites share Material + Texture pointer, differing only by UVs). **However**, GPU VRAM allocates an Atlas as an **indivisible monolithic block** — 3 tiny 64px icons in a shared Shop Atlas lock the entire multi-MB texture in VRAM and block `Addressables.Release`.

**Golden Rule:** Pack by **co-occurring screen lifecycle**, NEVER by visual category ("All Icons", "All Buttons"):

| Sprite Usage | Container | Max Size Guideline |
|---|---|---|
| Appears on **>= 3 screens** (frames, close buttons, Gold/Gem icons) | **Global Common Atlas** (resident from boot) | `1024x1024` or `2048x2048` |
| Belongs to **1 isolated feature screen** (Shop, Inventory, Gacha) | **Feature-Specific Atlas** (`Atlas_Shop`, loads/evicts with screen) | `1024x1024` or `2048x2048` |
| Short-lived seasonal promo (Halloween, Holiday) | **Dynamic Live-Ops Atlas** (Remote Addressables, never contaminates core) | `512x512` or `1024x1024` |
| Oversized backdrop or network-streamed avatar/banner | **Standalone Texture** (`RawImage` / Addressables) | Never atlas |

**Audit Threshold & Addressables Trap:**
- Flag a VRAM retention risk whenever the distinct sprites active on a screen use **`< 15%`** of the loaded atlas's pixel area, and avoid `4096x4096` atlases on 2–3 GB budget mobile devices (`4096x4096` RGBA32 = `64 MB`!).
- **`Sprite Atlas V2` + Addressables `Include in Build` Trap:** Always **uncheck `Include in Build`** on Sprite Atlases distributed via Addressables; leaving it checked packs a duplicate copy into the player build and loads **two copies** into memory at runtime.

## References (Load on Demand)

- PNG/JPEG vs ASTC hardware decode, exact 128-bit address/VRAM formulas, TBDR cache-miss bandwidth, `Read/Write Enabled` & Crunch traps & 3 failure modes of 6x6: [astc-compression-and-vram.md](./references/astc-compression-and-vram.md)
- Texture switch pipeline stalls, TBDR binning overflow, single-icon Addressables retention deadlock, `Sprite Atlas V2` `Include in Build` trap, lifecycle partitioning & `AtlasBudgetAuditor`: [texture-atlas-partitioning.md](./references/texture-atlas-partitioning.md)
