---
name: unity-save-systems
description: >-
  Architect crash-resilient, zero-hitch Unity 6 save systems: separate Storage
  Medium from Serialization Format (PlayerPrefs, JsonUtility, Newtonsoft.Json,
  MessagePack/Protobuf/MemoryPack), use Hybrid Centralized Infrastructure +
  Distributed ISaveable providers to prevent Split-Brain crashes, save multi-MB
  worlds via 3-Phase Async Snapshots + GZip + durable flush + File.Replace/.bak
  recovery, and evolve schemas safely with linear JObject migrations. Use when
  building, optimizing, or migrating Unity save/load pipelines.
---

# Unity 6 Save Systems, Async I/O & Schema Migration

Decouple **where data is stored (Storage Medium)** from **how object graphs are encoded (Serialization Format)**, centralize disk infrastructure without centralizing domain schemas, and never overwrite a player's only save file in place.

## 1. Storage Medium vs. Serialization Format Matrix

| Tool | Layer | Best Fit | Critical Constraint |
|---|---|---|---|
| **`PlayerPrefs`** | Storage (Registry / Plist / SharedPrefs) | **Device preferences only** (audio volume, language, graphics toggle) | Plaintext, synchronous blocking `Save()`, non-atomic -> **never store gameplay progression** |
| **`JsonUtility`** | Format (Native C++ JSON) | Flat static configs, fast zero/low-alloc loads (`FromJsonOverwrite`) | No `Dictionary`, no `Nullable<T>`, no root arrays, no nested lists, no polymorphism |
| **`Newtonsoft.Json`** | Format (Managed .NET JSON) | Evolving RPG/live-ops saves (`Dictionary`, `JToken`/`JObject` DOM, converters) | Reflection CPU + GC alloc -> **run off Main Thread**; protect DTOs from IL2CPP stripping (`link.xml` / `[Preserve]`); **never enable `TypeNameHandling`** without an allow-list `ISerializationBinder` (RCE) |
| **Modern Binary** (`MessagePack` AOT, `Protobuf`, `MemoryPack`) | Format (Compact bytes) | Release milestones, large/frequent saves (swap behind `ISaveSerializer`) | Use source generators/AOT codegen on IL2CPP; not human-readable; **NOT encryption**; **NEVER use deprecated/unsafe `BinaryFormatter`** |

## 2. Core Save Architecture Rules

1. **Hybrid Orchestrator + `ISaveable` (Eliminate Split-Brain & God Objects):**
   - Never let subsystems write independent files (`currency.dat` flushed, crash before `inventory.json` -> **Split-Brain** deletes gold with no item!).
   - Never dump every system into one monolithic `GameSaveData` class (tight coupling + constant Git merge conflicts).
   - **Pattern:** Subsystems implement `ISaveable` (`SaveKey`, `JToken CaptureState()`, `void RestoreState(JToken)`); `CentralSaveService` collects all tokens into one `RootSaveSnapshot` and persists **atomically in 1 file**.
2. **Zero-Hitch Multi-MB Saves (3-Phase Async Snapshot Pipeline):**
   - **Coroutines do NOT perform async I/O** — `JsonConvert` / `File.WriteAllText` inside a Coroutine still freezes the Main Thread!
   - **Phase 1 (Main Thread `< 1 ms`):** Shallow/deep copy live state into an isolated pure-C# Snapshot DTO (never pass live `List`s or `UnityEngine.Object`s to worker threads -> `Collection was modified` / `UnityException`).
   - **Phase 2 (Off-Thread via `Awaitable.BackgroundThreadAsync()` / `Task.Run` on native; time-sliced on WebGL):** Serialize -> stream compress (`GZipStream` `CompressionLevel.Fastest` / LZ4 cuts size 70–90%) -> write to `save.dat.tmp` in the **same directory** under **`Application.persistentDataPath`** -> call **`fileStream.Flush(flushToDisk: true)`** on the background thread before closing (`FlushAsync()` alone only hits OS page cache, not `fsync`/`FlushFileBuffers`, risking 0-byte files on power loss). *(WebGL: `FileStream` writes to in-memory `MEMFS` only — enable Unity 6 `autoSyncPersistentDataPath: true` or JS `FS.syncfs(false, ...)` to persist to `IndexedDB`.)*
   - **Phase 3 (Safe Swap, `.bak` Recovery & Integrity):** On first save (`!File.Exists(finalPath)`), use `File.Move(tempPath, finalPath)` (`File.Replace` throws `FileNotFoundException` if target is missing); otherwise `File.Replace(tempPath, finalPath, backupPath)`. Because `File.Replace` is not a single atomic POSIX syscall on Android/iOS (.NET Standard 2.1 also lacks `File.Move(..., overwrite: true)`), **always implement `.bak` fallback recovery on load**. Unkeyed **SHA-256** detects **accidental corruption / bitrot / truncated writes only** (NOT client tampering — use HMAC-SHA256 for casual tamper resistance or server-authoritative storage for competitive/live-ops).
3. **Versioned Schema Migration (Never Lose Veteran Saves):**
   - Wrap saves in `SaveEnvelope` with a monotonic integer **`SaveSchemaVersion`** decoupled from marketing `AppVersion`.
   - Never rely on CLR defaults (`0` wipes veteran streaks; `null` lists crash startup) or broad `try-catch` fallbacks that silently wipe corrupted/mismatched saves!
   - Apply a **linear `O(N)` single-step `ISaveMigrator` chain (`k -> k+1`)** directly on **`JObject` JSON DOM** before deserializing into the current model. Reject future versions (`saved > target`) and missing links explicitly; back up `.bak` before migrating; test **Golden Fixture Saves** from every shipped version in CI.

## References (Load on Demand)

- Storage vs Format, `ISaveSerializer`, Hybrid `CentralSaveService` + `ISaveable`, 3-Phase Async Snapshot + `GZipStream` + durable `Flush(true)` + `File.Replace`/`.bak` recovery + SHA-256/HMAC: [save-architecture-and-async-io.md](./references/save-architecture-and-async-io.md)
- CLR default & schema surgery hazards, 4 Migration Principles, `SaveEnvelope` + `ISaveMigrator` `JObject` chain, Golden Fixture CI tests: [save-schema-migration.md](./references/save-schema-migration.md)
