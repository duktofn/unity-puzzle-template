# Unity 6 Native Serialization Rules & Patterns

## 1. Attribute Matrix

| Dimension | `[SerializeField]` | `[Serializable]` | `[SerializeReference]` |
|---|---|---|---|
| **Namespace / Target** | `UnityEngine` / Instance Field | `System` / Class or Struct | `UnityEngine` / Instance Field |
| **Purpose** | Expose private/protected field to Unity Serializer & Inspector | Certify composite pure C# type layout | Serialize interfaces / abstract / polymorphic pure C# objects |
| **Storage Semantics** | Native Unity serialized layout | **Inline Value** (embedded copy) | **Managed Reference** (pointer tracking) |
| **Polymorphism, `null` & Cycles** | No (slices derived fields; inits empty object) | No (hits 10-level inline depth limit on cycles) | **Yes** (preserves subclasses, true `null`, cyclic graphs & bypasses 10-level inline limit) |
| **Common Pitfall** | Putting on C# auto-properties `{ get; set; }` | Expecting fields to appear without `[SerializeField]`; inline cycles hit depth limit | Cannot target `UnityEngine.Object` or structs; renaming/moving classes breaks assets without `[MovedFrom]` |

**Mental Model:** `[SerializeField]` marks the **container (field)**; `[Serializable]` certifies the **cargo (custom type)**.

## 2. The Four Native Serialization Filters

Every field must pass all 4 filters or Unity silently omits it:
1. **Filter 1 — Structural Eligibility:** Must be a non-static, non-const, non-readonly **instance field**. Unity **never** serializes C# auto-properties (`[SerializeField] public int Hp { get; set; }` fails — use `[SerializeField] private int _hp;` or `[field: SerializeField]` only with explicit awareness of compiler backing-field name fragility on rename).
2. **Filter 2 — Type Whitelist:**
   - *Supported:* Primitives (`int`, `float`, `double`, `bool`, `string`, `char`), Unity math structs (`Vector2/3`, `Quaternion`, `Color`, `Bounds`, `Matrix4x4`), `UnityEngine.Object` subclasses, 1D arrays `T[]`, `List<T>` of supported types, and **closed generic fields** (`MyBox<int>`, supported since Unity 2020.1+).
   - *Rejected natively:* `Dictionary<TKey, TValue>`, nested collections (`List<List<int>>`), multi-dimensional arrays (`int[,]`), **open/unbound generics**, interfaces/abstract classes without `[SerializeReference]`.
3. **Filter 3 — Inline Value vs. Reference Semantics:**
   - `UnityEngine.Object` (Prefab, ScriptableObject) stores a **GUID / InstanceID pointer**.
   - `[Serializable]` pure C# class stores an **Inline Value copy** -> two fields pointing to one C# instance in RAM become **two disconnected clones** after reload, and `[SerializeField] private BaseSkill _skill;` assigned `FireSkill` **slices away** all `FireSkill` fields!
4. **Filter 4 — Inline Recursion Depth Limit:** Applies to **inline by-value `[Serializable]`** structs/classes — **NOT** `[SerializeReference]`. Self-referential inline types (`public Node next;`) hit Unity's hard **10-level recursion depth limit** (Unity 2020.1+ / Unity 6; historically 7) and truncate. Unity 6 also ships Roslyn analyzers (`UAC1005`–`UAC1008`) to flag inline serialization cycles at compile time. Supporting cyclic graphs and bypassing the 10-level inline depth limit is a primary reason to use `[SerializeReference]`.

## 3. Production Solutions for Dictionaries & Polymorphism

### O(1) Serializable Dictionary (`ISerializationCallbackReceiver`)
- Store `[SerializeField] private List<TEntry> _serializedItems` for Inspector & YAML persistence, and rebuild `private readonly Dictionary<TKey, TEntry> _runtimeLookup` inside `OnAfterDeserialize()`.
- In `OnAfterDeserialize()`, use indexer assignment (`_runtimeLookup[item.Id] = item;`) instead of `.Add()` so accidental duplicate keys pasted by designers in the Inspector do **not** throw `ArgumentException`.
- Sync `_runtimeLookup` back to `_serializedItems` in `OnBeforeSerialize()` only if runtime edits must round-trip in Editor tooling.
- **Thread-Safety Warning:** `OnBeforeSerialize()` and `OnAfterDeserialize()` can execute on **non-main threads** (loading/serialization threads). **NEVER** call non-thread-safe Unity APIs (e.g., `GameObject`, `Transform`, `Resources`, `AssetDatabase`) inside them — keep callbacks strictly pure C#.

### Polymorphic Hierarchies & Cyclic Graphs (`[SerializeReference]`)
- Decorate `[Serializable]` on the abstract base and every concrete derived class (`BaseSkillEffect`, `InstantDamageEffect`, `FlatHealingEffect`).
- Declare `[SerializeReference] private List<BaseSkillEffect> _effects;` on the owning `MonoBehaviour` or `ScriptableObject` -> preserves derived parameters, polymorphism, true `null`, **cyclic object graphs, and bypasses the 10-level inline depth limit** without slicing.
- **Real Limitations:** Cannot target `UnityEngine.Object` subclasses or value types (structs). Serializes by full assembly/namespace/type name — renaming or moving a class breaks existing serialized assets unless annotated with `[UnityEngine.Scripting.APIUpdating.MovedFrom]`.

## 4. Inspector Troubleshooting Checklist
1. Is it an auto-property `{ get; set; }`, `static`, `const`, or `readonly`? -> Convert to explicit instance field.
2. Is it a `Dictionary`, `List<List<T>>`, or `T[,]`? -> Use `ISerializationCallbackReceiver` or a `[Serializable]` wrapper struct.
3. Are the custom type **and all nested custom types** marked `[Serializable]`?
4. Is the field typed as an `interface` or `abstract` base class? -> Use `[SerializeReference]`.
