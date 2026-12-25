# Profiler Workflows & Mobile OOM Triage

## 1. Locating Per-Frame `GC.Alloc` (3-Step Device Workflow)

20–50 KB/frame at 60 FPS = 1.2–3.0 MB/s -> fills heap every 4–5 s -> 50–100 ms hitch.

1. **Configure Build & Profiler:** For IL2CPP file/line numbers, set `Project Settings > Player > Other Settings > Configuration > IL2CPP Stacktrace Information` to **`Method Name, File Name, and Line Number`** (profiling builds only; increases build time & binary size; C++ inlining may still omit tiny helpers). Build **Development Build + Autoconnect Profiler** to the target device, then enable `GC.Alloc` call stacks in the **Profiler Window (`Window > Analysis > Profiler` -> `Call Stacks` -> `GC.Alloc`)** or via `Profiler.enableAllocationCallstacks = true`.
2. **Isolate the Spike:**
   - Open **Timeline View** (not Hierarchy View, which averages frames) on the spiked frame.
   - Match the Main Thread blocker:
     - `GC.Collect` / `GarbageCollector.CollectIncremental` -> per-frame GC churn.
     - `Resources.Load` / `AssetBundle.LoadAsset` / `Instantiate` -> synchronous disk load / prefab spike.
     - `Physics.Simulate` -> collision burst / `FixedUpdate` pileup.
   - Switch to **Hierarchy View**, sort descending by `GC Alloc`, expand `Update.ScriptRunBehaviourUpdate`, select `GC.Alloc`, and inspect **Call Stacks**.
3. **Micro-Scope Large Methods:** Wrap suspect inner blocks with `Unity.Profiling.ProfilerMarker`:
   - `using (s_Marker.Auto())` uses a stack `struct` (`constrained. callvirt Dispose`) -> **0 B GC Alloc**.
   - `GC.GetAllocatedBytesForCurrentThread()` is reliable in pure .NET unit tests (always run a **JIT warm-up call first**); inside Unity Test Framework, prefer `Unity.Profiling.ProfilerRecorder` (`"GC Allocated In Frame"`).

## 2. Silent Mobile OOM Triage (Jetsam / LMK)

Because `SIGKILL` terminates the process in ~1 ms at the OS kernel level, `try/catch`, `finally`, `OnApplicationQuit()`, Crashlytics, and Sentry do **not** run.

1. **Confirm OS Kill:**
   - **iOS:** *Settings > Privacy & Security > Analytics & Improvements > Analytics Data* -> open `JetsamEvent-*` -> verify `reason: "per-process-limit"` (e.g., ~1.2–1.4 GB dirty memory on a 3 GB iPhone).
   - **Android:** `adb logcat | grep -iE "lowmemorykiller|lmkd"` -> confirm `lmkd` `SIGKILL` (when low-memory trim callbacks fail to evict native RAM; note `TRIM_MEMORY_RUNNING_CRITICAL` is deprecated in Android 15 / API 35).
   - **Disk vs. Native RAM Trap:** A 150 MB APK/AAB (compressed on disk) can easily balloon to 500–700 MB native RAM at boot via Direct Inspector References + uncompressed asset multipliers. See `unity-addressables` for breaking Direct Reference Graphs with Pure Local Mode.
2. **3-Snapshot Memory Profiler Diff** (`Window > Analysis > Memory Profiler`):
   - **Snapshot 1 (Baseline):** Clean Main Menu after boot.
   - **Snapshot 2 (Peak):** Heaviest gameplay/VFX/audio scene.
   - **Snapshot 3 (Cool-down):** Return to exact Main Menu after full unload (`Addressables.Release`, `Resources.UnloadUnusedAssets`).
   - Compare **Snapshot 1 vs Snapshot 3** -> inspect **New Objects**:
     - C# objects -> inspect **GC Root** (static events, Singletons, closures).
     - `Texture2D` / `AudioClip` / `Mesh` / `AssetBundle` -> inspect **References** for unreleased handles or Managed Shells pinned by C# references.
3. **Inspect Native Memory Tab (Peak Snapshot):** Sort descending by Native Size; 75–90% of mobile RAM lives here.

## 3. Native Asset Memory Audit Checklist

| Asset Type | Red Flag | Fix & Savings | Exception |
|---|---|---|---|
| **Texture2D** | `RGBA32` / `ARGB32` (2048x2048 + mipmaps = ~21.3 MB); unneeded **Mipmaps on 2D UI** (+33% RAM) | Use **ASTC 6x6** (~2.4 MB, ~89% reduction) or **ASTC 8x8**; disable `Generate Mip Maps` on 2D UI sprites | Use ASTC 4x4 for crisp UI edges |
| **Texture2D / Mesh** | `Read/Write Enabled == true` (keeps duplicate CPU copy = **2x RAM / +100% overhead**) | Disable `Read/Write Enabled` | Keep on only for runtime `GetPixels`/`SetPixels` or procedural mesh edits |
| **AudioClip** | `Decompress On Load` on clips **> 5–10 s** (e.g., a 3–5 min 3 MB MP3/OGG BGM track expands to 31–60 MB raw PCM) | Use **`Streaming`** (BGM) or **`Compressed In Memory`** | Keep `Decompress On Load` only for short SFX (< 2 s) needing 0-latency playback |
| **Unmanaged C#** | `NativeArray` / `NativeList` / `NativeHashMap` without `Dispose()` | Enforce `IDisposable` / RAII and verify via `AtomicSafetyHandle` | None — every `Allocator.Persistent` / `TempJob` must be disposed |
| **Managed Shell Leak** | Static event or Singleton holding `Texture2D` / `GameObject` ref after destroy | Unsubscribe `-=` on teardown + `Addressables.Release` / `Resources.UnloadUnusedAssets` | None — setting a local ref to `null` does not free Native RAM |
