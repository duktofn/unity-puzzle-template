---
name: unity-content-and-balance-pipelines
description: >-
  Build self-serve, validated Unity 6 content and balancing pipelines so Game
  Designers scale 1,000+ RPG items or 500+ puzzle/campaign levels without dev
  bottlenecks, Prefab Git conflicts, or broken content. Covers Google Sheets/Excel
  importers, bidirectional progression validators, Runtime Flyweight tables with
  Hot-Reload, Cheat Harnesses, Parametric Variation, and Pure C# 3-Tier Level
  Validators. Use when scaling item catalogs, puzzle levels, or Designer workflows.
---

# Unity 6 Content & Balance Production Pipelines

At scale (500+ levels or 1,000+ items), content velocity is **Workflow Engineering**, not hiring more hands to click inside Unity Inspector. Engineers build self-serve tooling + automated guardrails; Game Designers own balance and content autonomously.

## 1. Data Workflow Maturity Routing

| Content Scale | Recommended Workflow | Why |
|---|---|---|
| **< 50 items / prototype** | Self-validating `ScriptableObject` (`[Min]`/`[Range]` + `OnValidate`/`Sanitize`) | Fast Inspector ergonomics, GUID asset links, zero Prefab YAML conflicts |
| **500–1,000+ RPG items / power curves** | **Google Sheets / Excel SSOT** -> Importer + **Pre-Validation Guardrails** -> **Runtime Flyweight Table** + Hot-Reload & Cheat Harness | Spreadsheets excel at power curves & stat budgets; Flyweight avoids heap bloat; shrinks iteration from 45 min to `< 5 s` |
| **100–500+ Puzzle / Campaign Levels** | **Level Contract** -> **Scene-Decoupled JSON/DTO** -> **Parametric Variation** on curated templates -> **Pure C# 3-Tier Automated Validator** | Expands dozens of handcrafted layouts into hundreds of balanced levels with zero `.unity`/`.prefab` Git conflicts or unsolvable boards |

## 2. RPG Bulk Balancing Pipeline (1,000+ Items)

1. **Single Source of Truth (Spreadsheets) + GUID-Safe Visuals:** Designers tune power curves in Google Sheets/Excel and export CSV/JSON; import numerical tables into a Master `ScriptableObject` / Flyweight database while keeping Sprite/Prefab/Audio links on Unity GUIDs (never raw typo-prone string paths in sheets).
2. **Pre-Validation Guardrails (`ItemDatabaseValidator`):** Run automatically on import & CI before data reaches runtime: positive unique `ItemId`, non-negative stats, and **bidirectional Progression Curve Anomaly checks** (independent of row order, comparing strictly within identical `Category` & `Rarity`).
3. **Runtime Flyweight + Hot-Reload (`ItemDataTable`):** Load immutable `readonly struct ItemStaticData` once into a pre-sized `Dictionary<int, ItemStaticData>`. Player inventory instances (`[Serializable] InventoryItemInstance`) store only tiny extrinsic state (`itemId`, `currentLevel`, `currentDurability`). `HotReload()` clears deleted entries (**tombstones**) and updates live stats in Play Mode without reloading scenes.
4. **Cheat Harness:** Provide 1-click archetype spawning, instant `itemId` equipping, and a fixed-armor Target Dummy for live DPS inspection.

## 3. Scalable Level Production Pipeline (500+ Levels)

1. **Lock Level Contract First:** Align entities, obstacle rules, Win/Deadlock conditions, and **difficulty tuning knobs** with Game Design before coding.
2. **Levels Are Data, Not Scenes:** Store levels as compact JSON/DTOs consumed by a generic runtime board interpreter (Live-Ops / Addressables ready).
3. **Parametric Variation Over Blind PCG:** Apply deterministic seeded knobs (`TargetMaxStackHeight`, `MaxDistinctColors`, obstacle density) onto handcrafted designer base layouts while **rebalancing invariants mathematically** (e.g., `Count % MatchGroupSize == 0`).
4. **Pure C# 3-Tier Automated Validator (Editor Save + Headless CI/CD):**
   - **Tier 1 (Hard Error):** Structural bounds, duplicate coords, `MaxStackHeight` overflow, invalid obstacle-cell combos.
   - **Tier 2 (Hard Error):** Mathematical parity & resource invariants (`colorCount % MatchGroupSize == 0`).
   - **Tier 3 (Simulation):** Greedy solvability pass separating proven **permanent obstacle deadlocks (`Error`)** from single-pass greedy **tray/capacity overflows (`Warning`)** so hard-but-solvable boards aren't false-rejected.

## Related Skills

- Unity Serialization, Config/Runtime/Logic boundaries & `OnValidate`/`Sanitize`: `unity-serialization-and-data-modeling`
- Remote CDN level delivery & 4-Tier Addressables partitioning: `unity-addressables`

## References (Load on Demand)

- 1,000+ RPG items pipeline, `ItemDatabaseValidator` bidirectional curve check, Flyweight `ItemDataTable` + `HotReload` tombstones, Cheat Harness: [item-balance-and-flyweight-pipeline.md](./references/item-balance-and-flyweight-pipeline.md)
- 4-Pillar 500-level pipeline, Parametric Variation rebalancing, Pure C# 3-Tier Automated Validator & CI NUnit tests: [level-pipeline-and-validators.md](./references/level-pipeline-and-validators.md)
