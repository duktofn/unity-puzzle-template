# Data-Driven Level Pipeline, Parametric Variation & Automated Validators

## 1. Approach Comparison (Scaling to 500+ Levels)

| Dimension | 100% Manual Scenes / Prefabs | Pure Unconstrained PCG | Data-Driven + Parametric Variation + Validator |
|---|---|---|---|
| **Velocity to 500 Levels** | Very slow (bound by manual Dev/Designer hours) | Instant, but heavy post-filtering | Fast: expands dozens of curated base templates into hundreds of stages |
| **Pacing & Feel** | High initially, degrades under crunch | Noisy with erratic difficulty spikes | Consistent: preserves handcrafted silhouette while flexing tuning knobs |
| **Broken / Deadlock Risk** | High without manual QA on every stage | Very high without heavy solver | Low: structure, parity, and deadlocks caught automatically on save & CI |
| **Team Bottleneck** | Engineers dragged into manual assembly | Engineers tuning complex PCG heuristics | Engineers build pipeline once; Designers self-serve content |
| **Build & Git Impact** | Binary bloat; `.unity`/`.prefab` merge conflicts | Minimal (seed only), hard to hand-edit | Compact JSON/DTO, clean Git diffs, Live-Ops / Addressables remote ready |

## 2. Parametric Variation Pattern (Controlled Multiplication)

Apply deterministic transformations on top of handcrafted designer base layouts rather than random noise:
- **Key Tuning Knobs:**
  - `TargetMaxStackHeight`: Lowering (1–2 layers) produces clean onboarding/breather stages; raising (4–6 layers) increases depth complexity on the same grid silhouette.
  - `MaxDistinctColors`: Scaling distinct colors (e.g., 4 -> 7) increases tray/buffer pressure naturally.
  - Obstacle placement & seeded shuffle (`new System.Random(variation.Seed)` — safe when baked into authoring-time JSON exports).
- **Mandatory Invariant Rebalancing:**
  1. Skip immutable cells (`ObstacleType.PermanentBlocker`).
  2. Clamp each cell's stack to `TargetMaxStackHeight` and collect active cube slots.
  3. Trim remainder slots (`total % MatchGroupSize`) and throw if `totalValidCubes == 0`.
  4. Generate colors in exact `MatchGroupSize` groups, Fisher-Yates shuffle with the deterministic `Seed`, and write back into slots -> guarantees **100% color parity** across every generated variant.
- **Cross-Version PRNG Warning:** `System.Random(seed)` is **not guaranteed deterministic across major .NET versions**. It is fine for baked authoring-time JSON exports, but if seeds are ever expanded at runtime across Unity/.NET upgrades, use a fixed-algorithm PRNG (`Unity.Mathematics.Random`, Xorshift, or PCG).

## 3. Pure C# 3-Tier Automated Level Validator

Write `LevelValidator` and `LevelValidationReport` (`bool IsValid => Errors.Count == 0`, `List<string> Errors`, `List<string> Warnings`, `EstimatedDifficultyScore`) in a Pure C# assembly (no `UnityEngine`/`UnityEditor`) so it runs identically in:
1. Custom Unity `EditorWindow` on every Designer **Save / Validate** click.
2. Headless CI/CD via Unity 6 EditMode NUnit sweeping all level JSONs in milliseconds before build/CDN upload.

### Validation Tiers
1. **Tier 1 — Structural Integrity (Hard `Errors`):**
   - Valid grid dimensions (`Width > 0`, `Height > 0`, `MatchGroupSize > 0`, `TrayCapacity >= MatchGroupSize`).
   - Non-null cells within bounds `[0..Width-1, 0..Height-1]`, zero duplicate coordinates.
   - `PermanentBlocker` cells contain 0 cubes; `StackColors.Count <= MaxStackHeight`; positive color IDs; `TotalCubes > 0`.
2. **Tier 2 — Parity & Resource Check (Hard `Errors`):**
   - Count occurrences per color ID; fail if any `count % MatchGroupSize != 0` (mathematically 100% unsolvable).
3. **Tier 3 — Solvability Heuristic Simulation (`Errors` vs `Warnings`):**
   - Simulate greedy picks (prioritizing exposed cubes completing a match in tray -> matching partial tray -> other exposed cubes) respecting obstacle unlock rules (e.g., `LockedUntilAdjacentCleared` requires an empty non-blocker orthogonal neighbor).
   - **Zero accessible moves remaining while cubes left -> Hard `Error`** (proven permanent obstacle deadlock).
   - **Greedy tray overflow or max-step cap -> `Warning` only** (a single-pass greedy heuristic without backtracking can false-positive on tricky-but-solvable hard boards; flag for designer review instead of blocking save).

## 4. Minimum Automated NUnit Coverage for the Pipeline
1. Easy vs Hard parametric variants from the same base layout both pass validation, match target `MaxStackHeight`, and order monotonically by `EstimatedDifficultyScore`.
2. Odd color parity fails validation (`!IsValid`) with a `MatchGroupSize` error.
3. Mutual permanent obstacle lock fails validation with a `Deadlock` hard error.
4. Tight-tray balanced board stays `IsValid == true` (`Errors.Count == 0`) while emitting a heuristic `Warning`.
5. Stack-height overflow and out-of-bounds coordinates emit hard errors; null/invalid inputs throw `ArgumentNullException` / `ArgumentOutOfRangeException` / `InvalidOperationException`.
