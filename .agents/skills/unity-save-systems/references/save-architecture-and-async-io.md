# Save System Architecture: Hybrid `ISaveable`, Async Snapshots & Atomic I/O

## 1. Storage Medium vs. Serialization Format

Separate `ISaveSerializer` (`byte[] Serialize<T>`, `T Deserialize<T>`) from disk/cloud storage so you can develop with readable `Newtonsoft.Json` and swap to AOT `MessagePack` / `MemoryPack` / `Protobuf` at release without touching gameplay code:
- **`PlayerPrefs`:** Strictly device preferences (volume, graphics preset, language). Never gameplay progression (plaintext Registry/Plist, blocking `Save()`, non-atomic).
- **`JsonUtility`:** Native C++ speed + `JsonUtility.FromJsonOverwrite(json, target)` (low/zero alloc) — ideal for flat static config tables, unsuitable for `Dictionary` / `Nullable<T>` / polymorphism.
- **`Newtonsoft.Json` (`com.unity.nuget.newtonsoft-json`):** Full `Dictionary`, `JToken`/`JObject`, custom `JsonConverter`. High reflection/GC cost -> keep off Main Thread, and guard serialized DTOs against **IL2CPP Managed Code Stripping** via `link.xml` or `[UnityEngine.Scripting.Preserve]`.
  - **CRITICAL Security Warning (CWE-502 / CA2326 RCE):** **NEVER** enable `TypeNameHandling` (`All`, `Auto`, or `Objects`) on untrusted/client save files without a strict allow-list `ISerializationBinder` — attackers can craft malicious `$type` payloads achieving arbitrary code execution. Keep **`TypeNameHandling.None`** and model polymorphism with explicit type discriminator fields + a custom `JsonConverter`.
- **Modern Binary (`MessagePack` AOT, `Protobuf`, `MemoryPack`):** Compact & fastest; enable **source generators / AOT codegen** (`MemoryPack` source generator, `MessagePack` `mpc` / source generator) for IL2CPP compatibility. **Never** use deprecated `System.Runtime.Serialization.Formatters.Binary.BinaryFormatter` (security vulnerabilities). Note binary != encryption; pair with integrity checks or server-authoritative storage as needed.

## 2. Hybrid Save Service (Centralized Infrastructure, Distributed Schemas)

| Architecture | Atomicity / Crash Safety | Module Autonomy & Git | Best Fit |
|---|---|---|---|
| **Decentralized (1 file/system)** | **Split-Brain risk** (gold deducted, crash before item saved) | High autonomy; fragmented I/O & cloud sync | Isolated prototypes / audio prefs |
| **Monolithic God `GameSaveData`** | Atomic single file | Terrible coupling; constant Git merge conflicts | 48h solo game jam |
| **Hybrid `CentralSaveService` + `ISaveable`** | **Atomic single `RootSaveSnapshot`** | **Full encapsulation** per subsystem DTO | Commercial live-ops & multi-dev teams |

### Contract & Flow
- `public interface ISaveable { string SaveKey { get; } JToken CaptureState(); void RestoreState(JToken state); }`
- `CentralSaveService`: rejects duplicate `SaveKey` registrations (`InvalidOperationException`); captures all providers on Main Thread into `RootSaveSnapshot { SchemaVersion, SavedTimestamp, Dictionary<string, JToken> SystemStates }`; dispatches single atomic off-thread write; on load, dispatches matching `JToken` per provider (missing keys leave newly added subsystems at safe defaults).

## 3. Zero-Hitch Multi-MB Saves (3-Phase Async Snapshot Pipeline)

Autosave hitches (60–150 ms) stem from **Main-Thread CPU serialization**, not SSD/UFS write speed. Wrapping `JsonConvert` / `File.WriteAllText` in a Unity Coroutine still blocks the Main Thread.

1. **Phase 1 — Immutable Memory Snapshot (`< 1 ms` Main Thread):** Copy active component/world fields into a pure-C# POCO snapshot (structs/arrays/copied lists). Never pass live gameplay collections or `UnityEngine.Object` references to worker threads (prevents `InvalidOperationException: Collection was modified` and Main-Thread `UnityException`).
2. **Phase 2 — Off-Thread Serialize, Compress & Durable Temp Write:** Always store save files under **`Application.persistentDataPath`** (and keep `save.dat.tmp` in the **exact same directory/volume**). On native Mobile/Desktop (`Awaitable.BackgroundThreadAsync()` or `Task.Run`; on single-threaded WebGL use cooperative time-slicing per `unity-threading-and-platform-concurrency`), serialize snapshot -> compress via `GZipStream` (`CompressionLevel.Fastest`) or LZ4 (**70–90% size reduction**, e.g., 5 MB -> 500 KB) -> write via `FileStream(..., useAsync: true)` to `save.dat.tmp` -> call **`fileStream.Flush(flushToDisk: true)`** on the background thread before closing.
   - **Durability / `fsync` Warning:** `await fileStream.FlushAsync()` only flushes managed C# buffers into the OS page cache — it does **NOT** invoke `fsync` / `FlushFileBuffers`. On sudden power loss or OS crash, a `FlushAsync()`-only file can still end up **0 bytes** on flash storage. Always call `fileStream.Flush(flushToDisk: true)` off the Main Thread prior to disposing the stream and swapping.
   - **WebGL `MEMFS` → `IndexedDB` Persistence:** On WebGL, `FileStream` writes to Emscripten's in-memory `MEMFS` (wiped on browser refresh) unless you enable Unity 6 **`autoSyncPersistentDataPath: true`** in WebGL template config or explicitly invoke JS `FS.syncfs(false, ...)` to flush to `IndexedDB`.
3. **Phase 3 — Safe Swap, `.bak` Fallback Recovery & Checksum:**
   - **First-Save Trap:** `File.Replace` throws **`FileNotFoundException`** if `filePath` does not exist yet — check `File.Exists(filePath)` first and use `File.Move(tempPath, filePath)` for the initial save.
   - **Cross-Platform Swap Caveat (Android/iOS & .NET Standard 2.1):** On Unix/mobile under Mono/IL2CPP (.NET Standard 2.1), `File.Replace(tempPath, filePath, filePath + ".bak")` is **not** a single atomic POSIX syscall (and `File.Move(src, dst, overwrite: true)` is unavailable in .NET Standard 2.1). Always keep `.tmp` in the same directory/volume as the target, preserve `.bak`, and **implement `.bak` fallback recovery on load** whenever the primary file is missing or fails deserialization/checksum validation.
   - **Integrity vs. Anti-Tamper:** Compute an unkeyed SHA-256 hash (`using var sha = SHA256.Create()`) in the envelope to detect **accidental corruption, bitrot, or truncated writes only** — it does **NOT** stop client tampering (a player editing the file can recompute SHA-256). Use **HMAC-SHA256** for casual client tamper resistance, or **server-authoritative storage** for competitive / live-ops economies.
