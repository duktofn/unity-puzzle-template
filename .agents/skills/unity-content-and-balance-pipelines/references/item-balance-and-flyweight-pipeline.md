# 1,000+ Item RPG Balance Pipeline, Pre-Validation & Runtime Flyweight

## 1. Why Manual Inspector Authoring Fails at 1,000+ Items

Game Designers balance RPGs via **Power Curves** (level 1–100 scaling) and **Stat Budgets** across archetypes — not typing isolated numbers into 1,000 Prefabs:
- **Prefab YAML Git Conflicts:** Tweaking a number on a Prefab re-serializes YAML/GUID order and collides with Artists/Engineers editing rigs or VFX.
- **Zero Systematic Validation:** Negative stats, blank/duplicate IDs, or inverted level curves go unnoticed until QA hits them in combat.
- **Heap Bloat:** Instantiating inventory items as `GameObject`/`MonoBehaviour` objects fragments Boehm GC Heap with duplicated static strings and base stats.

## 2. 3-Pillar Automated Balance Architecture

### Pillar 1: External Spreadsheet SSOT + GUID-Safe Asset Wiring
- Keep math formulas, cross-sheet lookups, and balance charts in **Google Sheets / Excel**, synced via an Editor menu importer or CI CLI from CSV/JSON. For CSV, always use an **RFC 4180 parser** (never naive `Split(',')`, which breaks on quoted descriptions or commas inside strings).
- **Asset Reference & Persistence Rule:** Do **not** type fragile raw asset paths in spreadsheets. Import numerical curves into a Master `ScriptableObject` database (or validated Addressables key registry) so Sprites, 3D Prefabs, and AudioClips remain GUID-protected. Any Editor importer mutating a Master SO **must** call `EditorUtility.SetDirty(db)` + `AssetDatabase.SaveAssets()` so changes persist to disk.

### Pillar 2: Pure C# Pre-Validation Guardrails (`ItemDatabaseValidator`)
Reject bad exports immediately with exact row/item error logs before runtime:
1. Positive `ItemId` (`> 0`) and `HashSet<int>` uniqueness check (catch duplicate primary keys).
2. Non-negative baseline attributes (`BaseDamage >= 0`, `BaseDefense >= 0`, `GrowthFactor >= 0f`).
3. **Monotonic Progression Anomaly Check (`O(N log N)`):** Group items into `(Category, Rarity)` buckets and sort each bucket by `RequiredLevel` (order-independent without `O(N^2)` pair scans, and prevents Level 50 Armor with `0` damage from clashing with Level 1 Weapons). Compare **normalized DPS / stat-budget** across ascending levels rather than raw `BaseDamage` alone so legitimate RPG sidegrades (e.g., fast low-damage dagger vs. slow heavy axe) are not false-flagged.

### Pillar 3: Runtime Flyweight (`ItemDataTable`) + Zero-Alloc Computation + Hot-Reload
- **Intrinsic State (Shared):** Immutable `readonly struct ItemStaticData` loaded once into a pre-allocated `Dictionary<int, ItemStaticData>(initialCapacity: 1000)` (avoids dictionary resizing).
- **Extrinsic State (Per-Instance):** Lightweight `[Serializable] InventoryItemInstance` holding only `itemId`, `currentLevel`, `currentDurability` (tiny save footprint, `JsonUtility`-compatible).
- **Safe Fallback & Zero-Alloc Math:** `CalculateEffectiveDamage(ItemDataTable table)` returns `0` if broken (`durability <= 0`) or unknown `itemId` (no crash on deleted items); uses `MidpointRounding.AwayFromZero` for deterministic integer scaling.
- **Tombstone-Clean `HotReload()`:** Calls `_items.Clear()` before repopulating so items deleted from the spreadsheet are evicted immediately rather than lingering as zombie exploits.

## 3. Shrinking Iteration from 45 Minutes to < 5 Seconds (Cheat Harness)
Pair `HotReload()` with an Editor **Cheat Harness** (`#if UNITY_EDITOR || DEVELOPMENT_BUILD`):
- 1-click **Archetype Spawning** (e.g., Level 90 Warrior profile without grinding 89 levels).
- **Instant Item Equipping** by `itemId` + upgrade level.
- **Fixed-Armor Target Dummy** displaying live DPS readouts.
