# Game Save Schema Migration Across Live-Ops Updates

## 1. Two Catastrophic Legacy Save Failure Modes

1. **Relying on CLR Defaults:** Deserializing an old save missing new fields sets value types to `0` (wipes a veteran's `WinStreak`) and reference collections (`InventoryItems`, `UnlockedSkillIds`) to `null` (triggers startup `NullReferenceException`).
2. **Schema Surgery (Type Changes):** Changing `"Currency": 50000` (int) to `"Currencies": { "Gold": 50000, "Gems": 120 }` (object) throws `JsonSerializationException`. If load code wraps deserialization in a broad `try-catch` falling back to `new SaveData()`, the update silently wipes 100+ hours of progress!

## 2. Four Core Migration Principles

1. **Decouple `AppVersion` from `SaveSchemaVersion`:** App store versions (`1.0.2`, `1.1.0`) change for hotfixes/SDKs. Track a strictly monotonic integer `SaveSchemaVersion` (`1, 2, 3...`) inside a `SaveEnvelope { int SchemaVersion; string PayloadJson; }` — increment **only** when persistent schema changes.
2. **Linear `O(N)` Single-Step Chain (`k -> k+1`):** Never write combinatorial `V1->V5`, `V2->V5` jump converters (`O(N^2)`). Enforce `migrator.ToVersion == migrator.FromVersion + 1` in `SaveMigrationPipeline` constructor; an old V1 save cascades `V1 -> V2 -> V3 -> ... -> Target`.
3. **Intermediate JSON DOM (`JObject` AST) Mutation:** Avoid hoarding obsolete `SaveDataV1`, `SaveDataV2`, `SaveDataV3` C# DTOs. Parse `envelope.PayloadJson` into `Newtonsoft.Json.Linq.JObject`, clone (`DeepClone()`) and mutate tokens in memory (rename keys, restructure primitives into nested `JObject`s, compute fair domain defaults from existing data, guarantee non-null `JArray`s), then deserialize the upgraded DOM once via `finalPayloadObj.ToObject<CurrentSaveModel>()`.
4. **Durable Backup & Rollback Safety:** Never overwrite the live save before migration completes in memory -> keep `.bak` in the same directory under `Application.persistentDataPath`, write the upgraded envelope to `.tmp`, call `fileStream.Flush(flushToDisk: true)` before closing, then swap via `File.Replace(tempPath, filePath, backupPath)` (or `File.Move` if the target does not yet exist — `File.Replace` throws `FileNotFoundException` on a missing target). Because `File.Replace` is not a single atomic POSIX syscall on Android/iOS (.NET Standard 2.1), always implement `.bak` fallback recovery on load if the primary file is missing or fails checksum/validation.

## 3. Mandatory Edge-Case Guards & CI Testing

- **Future Version Guard:** If `savedVersion > TargetVersion` (e.g., player synced a newer cloud save onto an outdated app build), **throw `InvalidOperationException`** and prompt to update app — never silently overwrite or wipe!
- **Missing Link Guard:** If any `k -> k+1` migrator is unregistered, throw immediately.
- **Strategy Trade-off:**
  | Approach | Type Mutations | Domain Defaults | Codebase Cleanliness | Best Fit |
  |---|---|---|---|---|
  | `[DefaultValue]` attributes | Crashes | Static constants only | Accumulates legacy attrs | Frozen schemas / prototypes |
  | **Step Migrator on `JObject` DOM** | **Full tree rewrite** | **Computed from old fields** | **Only current model + isolated migrators** | **Commercial live-ops & RPGs** |
  | Historical DTOs (`SaveV1`, `SaveV2`) | Custom mappers | Full C# logic | Heavy legacy class clutter | Custom binary-only formats |
- **Golden Fixture Saves (CI Regression):** Archive real anonymized save payloads from **every shipped schema version** (`v1.json`, `v2.json`, ...) in the test repo and run NUnit migration tests on every CI build verifying preserved currency/items, fair derived defaults, non-null collections, future-version rejection, and missing-link detection.
