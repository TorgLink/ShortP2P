<!-- DSH CURSOR RULES IMPORT START -->
# ShortP2P (submodule in TorgLink) — project instructions (DSH import)

> Snapshot for DeepSeek Harness, imported 2026-12-20 from `.cursor/rules` (2 files: `git-commit-message.mdc`, `one-entity-per-file.mdc`).
> Source of truth remains the Cursor rule files; this is a derived DSH-readable snapshot, not a new rule set. When a Cursor rule changes, update the snapshot too.
> DSH loads the whole file as project instructions. Cursor scope metadata is kept with every rule: `alwaysApply=true` applies always; a rule with `globs` applies to matching files; a rule without either is requested when its description is relevant.

The full text of each rule follows, unchanged except for the YAML front matter being shown as a scope line.

---

<!-- Source: .cursor/rules/git-commit-message.mdc -->

> Cursor scope: alwaysApply=true; Required git commit message format (ticket + English bullets)

# Git commit message format

When creating any git commit in this project, use this exact structure:

```
<TICKET>
- <what was done 1>
- <what was done 2>
```

## Rules

1. **First line: ticket number only** (example `SHO-3`). No other text on that line.
   - Take the ticket from the chat/dialog title, or from the user stating it at the start of the dialog.
   - If the ticket is unknown, ask before committing.
2. **Then one or more bullet lines** in English: `- <what was done>`.
   - Each bullet is a short, concrete description of a change in the commit.
   - Do not write a prose subject/body paragraph instead of bullets.
3. Apply this format for every new commit and for amend message corrections.

## Example

```
SHO-3
- add Development/Release/persistent Docker Compose run scripts for Messenger Server
- wire companion Postgres secrets into Persistence without host credentials files
```

## Anti-patterns (do not use)

```
- SHO-3 follow-up: describe everything in one sentence.

Adds detailed prose paragraphs instead of ticket + bullets.
```

---

<!-- Source: .cursor/rules/one-entity-per-file.mdc -->

> Cursor scope: alwaysApply=true; One top-level class/struct/record/enum/interface per file

# One entity per file

Each C# source file must contain **exactly one** top-level type: `class`, `struct`, `record`, `interface`, or `enum`.

## Rules

1. File name matches the type name (`Foo.cs` → `Foo`).
2. Keep command/query/result records out of the use-case class file — split them.
3. Nested **private** helper types inside a single top-level type are allowed.
4. When editing a file that already has multiple top-level types, split them before finishing.

## Example

```csharp
// ❌ BAD — command + use case in one file
public sealed record SendFooCommand(...);
public sealed class SendFooUseCase { ... }

// ✅ GOOD — SendFooCommand.cs / SendFooUseCase.cs (separate files)
```

<!-- DSH CURSOR RULES IMPORT END -->
