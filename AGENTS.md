# AGENTS.md — Repository Engineering Rules

## 1. Mandatory Skill Usage
- Before designing, writing, editing, or debugging any Unity/C# task, check available skills (workspace `.agents/skills/*` and installed skills such as `using-unity`) and read the relevant `SKILL.md` / reference files first.
- Never write third-party SDK code from memory; verify current package versions, `packages-lock.json`, and official documentation before integrating.

## 2. Think Before Coding (Simplicity First)
- Think through the problem, callers, and data flow before writing any code.
- **Must-Follow Rule:** If a 50-line implementation solves the problem with equivalent quality and no hidden trade-offs compared to a 200-line implementation, always choose the 50-line solution (less is more). 
- Avoid speculative abstractions, unused extension layers, and features outside approved specs (`docs/TEMPLATE_SPEC.md`).

## 3. Zero Comments in Code
- **NEVER write comments in source code** (no `//`, `/* ... */`, or `///` XML doc comments).
- Express intent exclusively through clear, precise type, method, property, and parameter names and small, focused functions.

## 4. Guard Audit Rule (No Redundant Guards)
- Before adding **any** guard clause (null check, state check, `isDestroyed`/Fake-Null check, duplicate-init guard, bounds guard), verify all three questions:
  1. **Who calls this?** (Every concrete call site and entry point.)
  2. **What is the lifecycle of each involved object?** (Creation order, DI scope ownership, disposal order.)
  3. **Is this guard actually needed?**
- If the invariant is already guaranteed by the caller or DI/scene lifecycle, **delete the guard**. Only keep guards at true external/untrusted boundaries (e.g., user input, disk/network I/O, optional capabilities, Unity teardown boundaries).

## 5. Living Codebase Index (`codebase.md`)
- `codebase.md` at repo root is the single source of truth for navigating the codebase.
- **Before reading code:** Consult `codebase.md` first and jump directly to only the files needed for the task. Do not scan unrelated directories.
- **After completing any task or phase:** Update `codebase.md` immediately.
- Every entry in `codebase.md` must document:
  - **File path & responsibility** (1-line purpose)
  - **Types (class / struct / interface / enum):** methods, properties/events
  - **Lifecycle:** who creates/registers it, when it initializes, and when it is disposed/destroyed
  - **Related types:** direct links/paths to collaborating types

## 6. Project Invariants (`PuzzleKit`)
- **Stack:** Unity 6.7 LTS (`6000.7.0f1`), C#, IL2CPP (no CoreCLR), URP (2D & Universal 3D Renderers), PrimeTween, UniTask, VContainer.
- **Zero-Core-Edit Boundary:** `Packages/com.puzzlekit.core` must never reference gameplay assemblies or concrete third-party SDK assemblies. If a feature appears to require editing Core for a specific game, stop and propose an extension point instead.
- **SDK Isolation:** Every third-party SDK sits behind a Core interface with an Editor Fake implementation and compiles in its own adapter `.asmdef`.
- **No Hardcoded Secrets/Config:** Never hardcode ad unit IDs, IAP product IDs, keys, or balance cooldowns; never commit secrets.
- **Excluded Folders:** Root `Art/` and `Anim/` are external asset storage and stay outside template packages and Git.
- **Coding Style:** Standard Unity C# (`_camelCase` private fields, `PascalCase` public members/methods, `I`-prefix interfaces, one primary type per file).
- **Documentation Language:** Keep `AGENTS.md`, `codebase.md`, and `docs/` in concise English to minimize token overhead.
