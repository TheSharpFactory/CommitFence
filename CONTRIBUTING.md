# C# Coding Rules

These rules apply to all production code, samples, and tests in every C# solution.
Aim behind every rule: object-oriented code that is elegant, simple, well spaced, clean, well organized, and easy for a person to read—clear names, small methods, no cleverness.

## Style, Syntax, and Readability

1. **Formatting and braces:** 4-space indentation, LF line endings, Allman braces (every `{` on its own new line), and no space between control-flow keywords and `(`: `if(condition)`, `for(var i = 0; ...)`, `foreach(var item in items)`, `while(running)`, `switch(kind)`, `using(var stream = ...)`, `catch(IOException ex)`. No consecutive blank lines, and never leave a statement immediately after a closing `}` without a blank line.
2. **Namespaces and `using` directives:** File-scoped namespaces (`namespace MyApp.Services;`). Place `using` directives outside the namespace with `System.*` namespaces sorted first, no blank lines separating `using` groups, and no duplicate or unused `using` directives. Every type belongs to a namespace.
3. **Names:**
   - `PascalCase` for classes, structs, records, enums, methods, properties, events, and `public`/`protected` fields (though instance fields should not be visible—use properties).
   - `IPascalCase` (`I` prefix) for interfaces.
   - `camelCase` for local variables and parameters.
   - `_camelCase` (leading underscore) for `private` fields (`_playerCount`).
   - Use C# language keywords (`int`, `string`, `bool`, `long`) instead of BCL type names (`Int32`, `String`, `Boolean`), and do not qualify members with `this.`.
4. **Explicit modifiers and `readonly`:** Always write accessibility modifiers explicitly (`public`, `private`, `protected`, `internal`) in standard C# order (`public/private/protected/internal static extern new virtual abstract sealed override readonly unsafe volatile async`). Mark private fields `readonly` whenever possible, and mark methods/members `static` when they do not access instance state. One form is exempt from the accessibility modifier: a partial method declared without a body (`partial void OnNameChanged();`), which C# allows only without one.
5. **One variable per line**, fields included. Use `var` for every local variable C# allows (built-in types, apparent types, and elsewhere). Put the type in the initializer when needed: `var total = 0L;`, `var target = (Camera)null;`.
6. **Always name the type in `new`:** Write `new Person()`, never target-typed `new()`. Example: `var person = new Person();` and `private readonly List<Item> _items = new List<Item>();`. Do not use C# 12 collection expressions (`[...]`).
7. **No primary constructors, no expression-bodied members (`=>`), and no `using var`:**
   - Write normal constructors, never primary constructors.
   - Use block bodies `{ ... }` for all methods, constructors, properties, accessors, indexers, and operators—never `=>`.
   - Use braced `using(var x = ...) { ... }` blocks, never `using var`.
8. **Space out method bodies:** Use blank lines inside methods so steps read apart, never one solid wall of code. Declare variables near their first use, grouped. Leave a blank line before the first action, between a declaration and its guard, after an early return, and between distinct steps. In tests, separate setup, action, and assertions with blank lines. In UI code, keep a label with its control and leave a blank line before the next control.
9. **Attributes and XML docs:** Put attributes on their own line above what they annotate, and XML documentation comments above the attributes.
10. **Loop counters:** Use `for(var i = 0; ...)` for zero-based loops, and `j`, then `k`, for nested inner counters active at the same time. Keep the bounds and direction the algorithm needs.
11. **Braces on control flow:** Every `for` and `foreach` has braces. A standalone `if` with a single-line body may omit braces; any multiline body always has braces. An `if` / `else if` / `else` chain must have braces on **every** branch—never mix braced and unbraced branches.
12. **Plain operators in conditions (no fancy patterns or null shortcuts):**
    - Write `value != null`, `tick >= first && tick <= last`, `&&`, `||`, `!`.
    - Do not use property, relational, `not`, or compound patterns (`is { } value`, `is not null`, `is > 0 and < 10`). Simple type pattern checks are fine: `if(ex is FileNotFoundException missingFile)`.
    - Do not use null-propagation (`?.`), null-coalescing (`??`, `??=`), throw expressions, or index/range operators (`^1`, `a..b`).
    - For nullable value types (`int?`), use `.HasValue` and `.Value` explicitly so a valid `0` keeps its meaning.
13. **Readable conditions:** Keep clarifying parentheses around relational and logical sub-expressions (`(a && b) || c`), removing only truly redundant outer ones. Give independent decisions names; if a long `||` chain mixes unrelated checks, extract a named predicate method with early returns.
14. **Avoid arrow code:** Return early when preconditions fail, `continue` past ineligible loop items, and extract private helper methods when a nested block has its own job. Keep nesting only when it clarifies an operation or resource lifetime.
15. **No local functions and no lambdas (including LINQ):**
    - Never declare methods inside methods; helpers are `private` methods on the owning type with inputs passed explicitly.
    - Never write lambdas or anonymous functions; callbacks use named methods or method groups.
    - No LINQ lambda chains (`Where(x => ...)`, `Select(x => ...)`): write plain `for` / `foreach` loops a person can read.
16. **No `switch` expressions:** Use `switch` statements only on enums and integers, never on strings or objects. For exceptions, write one `if` per concrete exception type followed by a fallback.
17. **No tuples:** Never use `ValueTuple` / `Tuple` as return types, parameters, fields, or locals, and never use tuple deconstruction (swap values with a temporary variable). Multiple values that travel together belong in a small named class with named properties.
18. **`int` for ordinary integers:** Use `uint` only when the range must exceed `int.MaxValue` or an external native/interop contract requires it.
19. **Static get-only properties instead of `const`:** Write `public static int MaxPlayers { get; } = 4;` instead of `public const int MaxPlayers = 4;` wherever C# allows it so references appear in IDE tooling. Use `const` only where compile-time constants are required by the language (attribute arguments, `case` labels, default parameter values).
20. **At most four parameters:** Any method or constructor needing more than 4 parameters takes a single request/options class named after the operation with named properties (`Draw(DrawRequest request)`). Place `CancellationToken` last when present.

## Files, Visibility, and Documentation

21. **`Program.cs` uses an explicit `Program` class and `Main` method** (`static void Main`, `static int Main`, or `static async Task Main`)—never top-level statements.
22. **One authored type per file**, with the file named identically to the type (classes, records, structs, enums, interfaces, and delegates). The rule does not apply to a type declared inside another type: a nested type stays in the file of its parent.
23. **File size:** Aim for at most 1,000 lines per file, and never exceed 1,500 lines. Split by responsibility into named types; put stateless operations in `static` classes.
24. **`JsonSerializerContext` placement:** Put every authored `JsonSerializerContext` in the project's `JsonContexts/` folder, one per file matching its type name.
25. **Minimal visibility:** Keep fields, helpers, and property setters `private` by default. Use `internal` for assembly-only types; inside an `internal` type, members are `public` or `private`. Never leave unused private members, unused locals, or unreachable code.
26. **XML documentation:** Fix missing-doc warnings at the source—first check whether the member actually needs to be `public`. On genuine `public` contracts, write a concise `<summary>`, `<param>` for each parameter, `<typeparam>` for each type parameter, and `<returns>` when non-void (stating units and meaning). Use `<inheritdoc/>` when matching an inherited contract.

## Strings, Collections, and Data

27. **Case-sensitive ordinal strings:** Use `string.CompareOrdinal(left, right) == 0` (or `StringComparison.Ordinal`) for string comparisons and `StringComparer.Ordinal` for dictionaries and sets. Preserve user-entered capitalization. Only deviate when external semantics require case-insensitivity (e.g., Windows paths or external protocols), and document why.
28. **Span-based text slicing:** Use `ReadOnlySpan<char>` (`AsSpan()`, `IndexOf`, `Slice`, `Trim`, `StartsWith`, `SequenceEqual`) instead of `string.IndexOf`, `Substring`, and `Split`. Allocate a `string` only when storing it or passing it to an API that requires one.
29. **Enums over string tokens:** Represent fixed vocabularies as an `enum` (with no duplicate values) or `int`, never raw strings passed between components. Parse external text once at the boundary.
30. **No magic strings:** Define protocol or format strings once as `static` get-only properties (Rule 19) shared by reader and writer.
31. **Freeze immutable lookups:** Any dictionary or set whose contents never change after initialization must be converted to `FrozenDictionary<TKey, TValue>` or `FrozenSet<T>` (with `StringComparer.Ordinal` for string keys): populate a normal `Dictionary` or `HashSet` in a loop, then call `.ToFrozenDictionary()` / `.ToFrozenSet()` once. A frozen collection is a class-level member: a `readonly` field or a get-only property. Never freeze a collection that a method builds, uses, and throws away; that one stays a plain `Dictionary` or `HashSet`.
32. **Numeric built-in IDs:** Persist and load built-in IDs as numbers (including in JSON), not strings.
33. **Backward compatibility:** Before a project has real users, update file formats and bundled data directly without legacy readers. Once it has users, provide a migration preserving existing files' meaning.

## Real-Time Loops (Games, Animation, Rendering)

34. **Zero avoidable per-frame allocations:** Audit everything reachable from the frame loop (event pump, simulation, rendering, HUD) for `new` allocations, array creation/copies, captured delegates, `List.Contains` linear scans, and unreserved `List.Add` growth.
35. **Build fixed lookups once before the loop** (frozen per Rule 31), keeping a separate pre-sized list when iteration order matters.
36. **Reuse buffers across frames** and pre-size collections before entering the loop. Measure both warmed frames and capacity-boundary frames, separating required GPU uploads from avoidable CPU copies.

## Project Setup, Dependencies, and Verification

37. **Target `.NET 11` and `.slnx`:**
    - Every project targets `net11.0`.
    - Solutions use `.slnx` (never `.sln`; migrate legacy solutions via `dotnet sln <name>.sln migrate`).
    - Set `<RootNamespace>`, `<GenerateDocumentationFile>true</GenerateDocumentationFile>`, and `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`.
    - Use explicit `using` directives and classic reference types: **do not** enable `<ImplicitUsings>`, `<Nullable>`, `#nullable`, nullable `?` reference annotations, or the null-forgiving `!` operator.
38. **English diagnostics and invariant formatting:** Set `<SatelliteResourceLanguages>en-US;en</SatelliteResourceLanguages>` and `<ResourceLanguages>en</ResourceLanguages>` on executables, format persisted numbers/diagnostics with `CultureInfo.InvariantCulture`, and assert English output in tests.
39. **Dependencies:** Ask before adding any UI library. Keep test-only packages out of runtime projects. Use standard NuGet restore (no exact version pins, no `packages.lock.json`, no locked mode) and document the source of any native binary.
40. **Build only real requirements:** Document speculative edge cases as deferred rather than building unrequested machinery. In existing codebases, read first, match existing structure, and change only what the task needs.
41. **Definition of done:**
    - Every feature has xUnit unit tests; every bug fix starts with a failing xUnit test reproducing the bug.
    - Build both `Debug` and `Release` with zero warnings/errors.
    - Pass `dotnet test` and `dotnet format --verify-no-changes`.
    - Verify test discovery if test visibility changed, and never delete a test without naming the surviving test that covers the same failure.

## In this repository

CommitFence checks these rules on its own source. `team/commitfence.json` holds a check for every rule a machine can
check, and the repository's `commitfence.json` extends it and adds the rules that belong to this product alone. Before
a commit, run `commitfence review --staged`; `commitfence review --all` reviews the whole repository. A change is
accepted when the review finds nothing in it.