---
name: unity-memory-gc-profiling
description: >-
  Diagnose and optimize Unity memory usage, Boehm GC spikes, heap fragmentation,
  and silent mobile OOM crashes (iOS Jetsam / Android LMK). Use when investigating
  periodic FPS hitches, RAM not decreasing after GC.Collect(), Update() GC Alloc
  churn, Incremental GC stutters, or silent mobile crashes, or when auditing Unity
  Profiler / Memory Profiler captures and native asset import budgets.
---

# Unity Memory, GC & Profiling

Diagnose memory and frame-time issues from real device measurements before changing code. Unity's mobile RAM is split across three tiers: **Managed Heap (C#, ~3–8%)**, **Unmanaged C# (`Unity.Collections`)**, and **Native Engine Memory (C++ Textures/Meshes/Audio/Shaders, 75–90%)**.

## Symptom Routing

| Symptom | Primary Suspect | First Action | Reference |
|---|---|---|---|
| Periodic 50–120 ms hitch every 3–5 s at 60 FPS | Per-frame `GC.Alloc` overwhelming 3 ms Incremental GC slice -> forced Full STW | Real-device Dev Build -> Profiler Timeline -> `Allocation Callstacks` | [boehm-gc-and-fragmentation.md](./references/boehm-gc-and-fragmentation.md), [profiler-and-oom-triage.md](./references/profiler-and-oom-triage.md) |
| `GC.Collect()` runs, but OS RAM (RSS/PSS) does not drop | Boehm non-compacting High-Water Mark, heap fragmentation, or Native Engine RAM | Compare `GetMonoUsedSizeLong()` vs `GetMonoHeapSizeLong()`; run 3-Snapshot Memory Profiler diff | [boehm-gc-and-fragmentation.md](./references/boehm-gc-and-fragmentation.md) |
| Silent mobile crash (no C# exception / empty Crashlytics) | OS `SIGKILL` (iOS Jetsam `per-process-limit` or Android `lmkd`) from Native RAM bloat | Check `JetsamEvent-*` / `adb logcat \| grep -i lowmemorykiller`, then Memory Profiler Native tab | [profiler-and-oom-triage.md](./references/profiler-and-oom-triage.md) |
| `Update.ScriptRunBehaviourUpdate` allocates 20–50 KB/frame | Strings, non-`NonAlloc` APIs, closures, boxing, or native getters | Enable `GC.Alloc` Allocation Callstacks + IL2CPP file/line stacktrace + `ProfilerMarker.Auto()` | [profiler-and-oom-triage.md](./references/profiler-and-oom-triage.md) |

## Non-Negotiable Rules

1. **Never profile performance or GC on Unity Editor.** Editor overhead (IMGUI/UI Toolkit, Inspector reflection) and Editor Mono GC differ fundamentally from device IL2CPP. Always use a **Development Build + Autoconnect Profiler** on the target device.
2. **Avoid Deep Profiling for CPU timing and mobile runs.** Although Unity 6 supports Deep Profiling on IL2CPP Player builds (`Development Build` + `Deep Profiling` / `BuildOptions.EnableDeepProfilingSupport`), instrumenting every call heavily distorts timing on small functions (~100x) and risks OOM on mobile devices. Prefer **Allocation Callstacks (`GC.Alloc`)** + targeted `ProfilerMarker.Auto()` instead.
3. **Never call `GC.Collect()` reactively during gameplay.** It causes Stop-the-World spikes, never compacts Boehm Heap, and never frees Native Engine RAM or OS RSS. Reserve throttled `GC.Collect()` strictly for **Safe Windows** (loading screens, match end, menu transitions).
4. **Do not rely on Incremental GC to hide hot-path churn.** Incremental GC only time-slices the Mark phase (~3 ms default), adds Write Barrier CPU tax on every reference write, does not compact, and falls back to synchronous STW when allocation rate exceeds mark throughput.
5. **Target budget:** `0 B/frame` GC Alloc in `Update`, `FixedUpdate`, `LateUpdate`, and recurring combat loops.

## Audit & Verification Flow

1. **Classify the failure:** Frame-time churn -> **CPU Profiler (Timeline + Allocation Callstacks)**. Growing RAM / OOM -> **OS crash logs + Memory Profiler 3-Snapshot Diff**.
2. **Verify fragmentation:** Compare `Profiler.GetMonoUsedSizeLong()` vs `Profiler.GetMonoHeapSizeLong()`. A wide gap (e.g., 10 MB used vs 60 MB heap) confirms fragmentation.
3. **Verify leak closure:** Capture 3 Memory Profiler snapshots (**Baseline** clean menu -> **Peak** heavy combat -> **Cool-down** back to clean menu after unload). Diff Baseline vs Cool-down; **New Objects** must contain zero level assets or scene controllers.
4. **Verify native budgets:** Audit Texture compression (ASTC role presets & 2D UI Mipmaps — see `unity-textures-and-atlases`), `Read/Write Enabled` flags (Texture & Mesh), and AudioClip Load Type (`Streaming` / `Compressed In Memory` vs `Decompress On Load`). For GPU/rendering FPS drops and thermal throttling, use `unity-mobile-gpu-rendering`.
