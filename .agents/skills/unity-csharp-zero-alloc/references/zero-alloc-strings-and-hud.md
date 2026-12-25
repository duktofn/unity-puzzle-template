# Zero-Alloc Strings & HUD Text Formatting (Unity 6)

`1 KB/frame * 60 FPS = 60 KB/s = 3.6 MB/min = 216+ MB/hour`.

## Common String & HUD Traps

- **Concatenation vs. Interpolation (Unity 6 / C# 9):**
  - `"HP: " + hp + "/" + maxHp`: modern Roslyn lowers this to `string.Concat("HP: ", hp.ToString(), "/", maxHp.ToString())` — it does **not** box `int`, but still allocates **3 heap strings** (`hp.ToString()`, `maxHp.ToString()`, and the result string), so it remains banned on hot paths.
  - `$"{hp}/{maxHp}"`: on Unity 6 C# 9 (no C# 10 `DefaultInterpolatedStringHandler`), interpolation **does** lower to `string.Format(string, object, object)` -> boxes each primitive (`24 B` minimum on 64-bit) plus allocates the new string (**up to 3 heap allocs per call**).
- **Per-Frame `StringBuilder`:** `new StringBuilder()` in `Update` allocates the builder + internal `char[]` every frame. Reusing a cached `StringBuilder` with `.Clear()` still allocates a new `string` on **`.ToString()`** every frame when assigned to `Text.text` or `TMP_Text.text` (`TMP_Text.SetText(StringBuilder)` avoids `sb.ToString()` in Player builds, though it still syncs a string in `#if UNITY_EDITOR` and still requires a dirty check).
- **Equality Guard Illusion (`Text.text` / `TMP_Text.text`):** Both skip marking the mesh dirty if `m_text == value`, **but** polling in `Update()` still pays boxing, string allocation, and character-by-character comparison 60 times/sec. Replace polling with push events (see `unity-ui-architecture`).
- **TMP `SetText` CPU Trap:** Unlike `TMP_Text.text = s` (skips if equal), `TMP_Text.SetText(...)` **unconditionally marks TMP dirty and forces a mesh rebuild every frame** even if values did not change.

## 3-Level Fix Hierarchy

1. **Level 1 — Pre-Allocated `string[]` Lookup Table (Bounded Integers):**
   - Pre-populate `static readonly string[] s_Table = new string[1000]` for HP %, seconds `0..59`, ammo `0..99`, FPS `0..240`.
   - Single-branch bounds check: `(uint)value < (uint)s_Table.Length ? s_Table[value] : value.ToString()`.
   - **Pitfall:** Never concatenate a lookup result with `+` (`"HP: " + Lookup(hp)` still allocates).
2. **Level 2 — `TMP_Text.SetText` + Mandatory Dirty Check:**
   - `tmp.SetText("HP: {0} / {1}", hp, maxHp)` (or `tmp.SetText(cachedSb)` in Player builds) writes directly into TMP's internal `m_TextBackingArray` (**0 B GC**).
   - **Always gate with cached previous values** (`if (hp == _lastHp && maxHp == _lastMaxHp) return;`; for floats use an epsilon like `Mathf.Abs(val - _lastVal) < 0.1f`).
   - **Localization caveat:** `SetText(string, float)` hardcodes `.` as decimal separator and ignores `CultureInfo`.
3. **Level 3 — `Span<char>.TryFormat` / `ZString` / `ref struct` Builder + `TMP_Text.SetCharArray`:**
   - Use for high-frequency combat logs, floating damage numbers, chat, or composite HUD feeds (**0 B GC**).
   - In Unity 6 (.NET Standard 2.1), write numbers directly into a cached `char[]` buffer via `value.TryFormat(buffer.AsSpan(offset), out int written)` (or a `ref struct` builder backed by `stackalloc` / `ArrayPool<char>.Shared` such as `ZString`), then push straight to TMP with **`tmp.SetCharArray(_buffer, 0, totalLen)`** (always behind a dirty check!).

## Strategy Comparison Matrix

| Method | GC Alloc | CPU Cost | Static RAM | Best Fit |
|---|---|---|---|---|
| `+` / `$""` | High (`40–120 B`/call) | Low per call, GC spikes | Low | Static popups opened once |
| Cached `StringBuilder` | Allocates on `.ToString()` (`SetText(sb)` avoids in Player) | Moderate | Low | Cold I/O, config/log export |
| `string[]` Lookup Table | **0 B** | Near-zero `O(1)` | Tens of KB | Bounded ints (`0..999`: %, ammo, timer) |
| `TMP_Text.SetText` + Dirty Check | **0 B** | Low (skip if unchanged) | Minimal | Dynamic HUD stats, score, HP |
| `TryFormat` / `ZString` + `SetCharArray` | **0 B** | Very low (IL2CPP-friendly) | Minimal / pooled | High-throughput combat logs, damage feeds |
