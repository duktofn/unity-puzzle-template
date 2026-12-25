# ASTC Block Compression Internals & Mobile VRAM Math

## 1. Disk File Size vs. GPU VRAM Footprint

- **PNG / JPEG** use variable-rate sequential stream compression (DEFLATE / DCT). GPUs need **O(1) random texel access** at arbitrary `(u, v)` in a single clock cycle, so PNG/JPEG must be CPU-decompressed into raw linear buffers (`RGBA32`: `2048 x 2048 x 4 B = 16.00 MB`, or `21.33 MB` with `+33.3%` mipmaps) before uploading to VRAM.
- **ASTC (Adaptive Scalable Texture Compression)** stays compressed inside VRAM from load until eviction; fixed-function GPU Texture Sampling Units decode active blocks on the fly into L1/L2 Texture Cache.

## 2. The Fixed 128-Bit Container Law

Regardless of block footprint (`4x4` through `12x12`), **every ASTC block encodes into exactly 128 bits (16 bytes)**:
- `Memory Address = BaseAddress + (block_y * BlocksPerRow + block_x) * 16` (`O(1)` lookup).
- `Bits Per Pixel (bpp) = 128 / (BlockWidth * BlockHeight)`.
- `BaseBytes = ceil(Width / BlockWidth) * ceil(Height / BlockHeight) * 16` (for mipmaps, sum across descending `>>= 1` levels down to `1x1`, capping `Math.Max(1, dim)`).

### 2048x2048 Reference Table *(table `MB` values are binary MiB, `1024^2` B)*

| Format | Pixels/Block | bpp | VRAM (No Mipmaps) | VRAM (+Mipmaps) | Reduction vs RGBA32 |
|---|---|---|---|---|---|
| RGBA32 | 1 | `32.00` | `16.00 MB` | `21.33 MB` | Baseline |
| ASTC 4x4 | 16 | `8.00` | `4.00 MB` | `5.33 MB` | `-75.0%` |
| ASTC 5x5 | 25 | `5.12` | `2.56 MB` | `3.41 MB` | `-84.0%` |
| **ASTC 6x6** | **36** | **`3.56`** | **`1.78 MB`** | **`2.37 MB`** | **`-88.9%`** |
| ASTC 8x8 | 64 | `2.00` | `1.00 MB` | `1.33 MB` | `-93.8%` |
| ASTC 10x10 | 100 | `1.28` | `0.64 MB` | `0.85 MB` | `-96.0%` |
| ASTC 12x12 | 144 | `0.89` | `0.44 MB` | `0.59 MB` | `-97.2%` |

## 3. Why ASTC 6x6 Is the Mobile Sweet Spot

1. **TBDR External Memory Bus Relief:** On mobile SoCs, Texture Cache misses pull data across external LPDDR DRAM — the main driver of heat and thermal throttling. Standardizing 3D textures on `4x4` more than doubles bus traffic (`2.25x`) compared to `6x6`; `6x6` slashes VRAM and bus traffic by **> 55%** vs `4x4` while holding `1.78x` the data density of `8x8`.
2. **Smartphone PPI Masking:** At 320–460 PPI viewed from 25–35 cm, minor interpolation differences between `4x4` and `6x6` across natural 3D surfaces (character albedo, rock, foliage) are imperceptible in motion.

## 4. Three Failure Cases of Global ASTC 6x6

1. **High-Contrast UI Text, Crisp Icons & Font Atlases:** Steep color transitions across 36 pixels in 128 bits cause edge bleeding and ringing halos -> use **ASTC 4x4** (or **RGBA32** for tiny `128x128`/`256x256` icons).
2. **Smooth Gradients & Skyboxes:** 128-bit endpoint interpolation quantizes smooth gradients into visible banding -> drop to **ASTC 4x4** and apply **dithering** during DCC export.
3. **Normal Maps:** Human perception is hyper-sensitive to normal vector perturbation on specular highlights; `6x6` produces mottled glossy noise -> set `Texture Type = Normal Map` (dual-channel `X,Y`) and restrict to **ASTC 4x4** or **ASTC 5x5**.

## 5. High-Impact Mobile Import Traps (Unity 6)

1. **`Read/Write Enabled` (`Texture.isReadable`):** Leaving `Read/Write Enabled` checked retains a full system-RAM copy on the CPU in addition to the GPU VRAM upload — **doubling total memory footprint** for that texture. Keep it disabled on all standard art/UI textures unless runtime CPU readback (`GetPixels` / `GetRawTextureData`) is explicitly required.
2. **`Crunch Compression` Misconception:** Crunch is a lossy secondary compression layer supported **only for DXT and ETC2** — it is **unsupported for ASTC**. Even on supported formats, Crunch shrinks **disk / download size only** (decompressed to regular DXT/ETC2 on load) and does **NOT** reduce runtime GPU VRAM.
