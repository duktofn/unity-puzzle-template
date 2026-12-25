# Boehm GC, Heap Fragmentation & Incremental GC

## OS Virtual vs. Physical Memory (Mobile)

- Mobile OSes assign virtual pages (typically **16 KB** on ARM64 iOS and Android 15+ 16 KB page-size devices, **4 KB** on older Android/x86 devices). `mmap` reserves virtual address space (`VSize`), which is not physical RAM until written (**Dirty Pages** -> counted in **RSS / PSS / Dirty Memory**).
- iOS and Android have **no flash swap partition**. Clean pages (code, mmap'd assets) can be evicted; dirty pages can only be compressed in RAM (`zRAM` / Apple Memory Compressor). Exceeding dirty limits triggers immediate kernel `SIGKILL` (iOS **Jetsam**, Android **LMK**).

## Boehm-Demers-Weiser GC Mechanics

Unity's Mono and IL2CPP runtimes use **Boehm GC**:
- **Non-generational:** Full collection scans the entire reachable object graph from GC Roots (statics, thread stacks, CPU registers, Native C++ Strong GCHandles).
- **Non-compacting:** Live objects are never relocated (preserves C++ native pointers). Freed slots go into an internal **Free List** for future `new` reuse rather than being compacted or immediately released.
- **High-Water Mark:** Runtime requests OS memory in **1–8 MB** virtual blocks. While Unity 6 may eventually release completely empty full pages back to the OS on most platforms, timing is unguaranteed and reserved virtual address space is never returned—so treat peak Managed Heap as a practical High-Water Mark.
- **Heap Fragmentation ("Swiss Cheese"):** Short-lived small objects (32–256 B) allocated between long-lived objects leave scattered small gaps. A later contiguous allocation (e.g., `new byte[2 * 1024 * 1024]`) cannot fit any single gap even if 8 MB total is free -> forces OS block expansion and raises the High-Water Mark permanently.

### Runtime Heap Check APIs

- `Profiler.GetMonoUsedSizeLong()` — live C# object bytes.
- `Profiler.GetMonoHeapSizeLong()` — reserved Managed Heap (High-Water Mark). Large divergence proves fragmentation.
- `Profiler.GetTotalAllocatedMemoryLong()` / `Profiler.GetTotalReservedMemoryLong()` — engine-wide allocated vs OS-reserved memory.

## Incremental GC Reality Check

Default in Unity 6 (unsupported on WebGL), still built on non-generational, non-compacting Boehm GC. Slices the **Mark** phase via `GarbageCollector.incrementalTimeSliceNanoseconds` (default `3_000_000` ns = **3 ms**).

Why Incremental GC still stutters:
1. **Allocation rate > 3 ms mark throughput:** Free List exhausts before Mark finishes -> runtime aborts slicing and forces synchronous **Full STW GC (60–120 ms)** (`GarbageCollector.CollectIncremental` spike).
2. **Write Barrier CPU tax:** Every reference-field write pays a write barrier check to maintain mark consistency -> **higher total CPU cost** over time than STW.
3. **Fragmentation, Lazy Sweep & Finalization:** Still cannot compact gaps. Boehm GC performs **lazy (on-demand) sweeping** as subsequent allocations occur (not a single synchronous stop-the-world sweep phase on the Main Thread), while C# finalizers run on a dedicated finalizer thread with Unity native object teardown deferred to the Main Thread.

**Rule:** Treat Incremental GC as a cushion for cold/peripheral allocations (menus, transitions), never as permission to allocate per frame.

## Mitigating Fragmentation & Spikes

### Reusable Buffers (`ArrayPool<T>` + `Span<T>`)

Avoid variable-size `new byte[payloadSize]` in hot loops. Rent from `System.Buffers.ArrayPool<T>.Shared` wrapped in a `readonly struct` RAII handle (`using var`) exposing `Span<T>` / `ReadOnlySpan<T>`:
- `ArrayPool<T>.Rent(minimumLength)` returns a bucket-rounded array (`RawArray.Length >= minimumLength`). **Always bound iteration by requested `Length` or `Span`, never `RawArray.Length`.**
- Return in `Dispose()` via `_pool.Return(_array, clearArray: false)` for primitives (`clearArray: true` if holding reference types to avoid retaining GC roots).
- Never let a `using var` handle escape its local scope or be used after `Dispose()`.
- Use `NativeArray<T>` only when zero managed heap touch is required and strict `Dispose()` discipline is enforced. Prefer plain `new T[]` for infrequent cold-path allocations.

### Proactive GC in Safe Windows

Trigger `GC.Collect()` (and `Resources.UnloadUnusedAssets()` on major scene loads) **only** during Safe Windows (loading screens, match end, pause/menu transitions):
- Throttle with a minimum cooldown (e.g., 15 seconds) so rapid menu switches do not stall.
- Reset any static cooldown timestamp with `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` to stay safe under disabled Domain Reload.
