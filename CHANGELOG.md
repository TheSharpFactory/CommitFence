# Changelog

## 1.0.0.58 - 2027-01-01
- Catch regressions in rule edits, Git reviews and desktop fixes
  Compare saved settings, platform file names and offered versions against
  independent expectations. Exercise the CLI with two Git indexes, check
  the rule trial verdicts for direct and recursive paths, and require the
  repair action when the pre-push hook is missing.
  Check fix eligibility from the reviewed rules and verify the actual file
  written by each command and desktop action. Wait for the initial staged
  lookup before holding the explicit refresh so the test can detect stale
  results without racing disposal of the release signal.
- Check the facts shown for a push and remove unused review code
  Assert that each push verdict shows the file count and time without a
  staged or folder label. Drop duplicate scope and index cases already
  covered by real Git runs, and remove checks of fixtures and defaults.
  Remove the unused SectionHead control and two uncalled filesystem
  operations with their test forwarding methods. Call Add directly for
  statements and constructs and keep the directive visitor as an ordinary
  private method. The visitor order and artifact parent stack stay intact.

## 1.0.0.57 - 2027-01-01
- Keep var advice safe when another file can change the selected constructor
  Check out declarations in target-typed new expressions in conditional
  for initializers and block lambdas with a known delegate type. Follow
  the sources of other arguments so applying suggested type changes
  together cannot silently switch the constructor in these cases.
  Check inherited members and extensions on partial receivers even when
  a method is named after its return type. Leave the uncertain declaration
  alone and report missing information. Keep advice for known inputs,
  including members of System.Array.
  Compile the regression examples with the second declaration present
  and verify which overload runs, in both directions of the style rule.
- Test variable style categories on calls with a known receiver
  Use the nonpartial Conv fixture for the inherited ToString and extension
  ToGen checks. Keep their built-in and apparent-type assertions in both
  directions independent of the missing-file checks on partial types.

## 1.0.0.56 - 2026-12-31
- Check out-variable style in target-typed constructors
  Apply IDE0007 and IDE0008 to out declarations inside new(...) when
  the constructor and inferred variable type stay the same. Bind the
  surrounding expression with its target, including conditional yield
  returns, and check the effects of suggestions applied together.
  Follow the members and inferred delegates that supply the target
  type. Report missing information when another file could change
  lookup and make a seemingly safe edit select a different overload.
  Exercise both preferences and check actual Roslyn bindings with and
  without a second partial declaration, alongside stable controls.

## 1.0.0.55 - 2026-12-31
- Keep var advice from changing the overload selected by a lambda
  Include indexers and conditional indexer access in the existing overload
  check. Follow a returned lambda through the statements around its return
  so the checker can compare the enclosing call before recommending var.
  Respect local function boundaries and keep safe recommendations.
  Exercise both choices with real compiler bindings, including cases where
  applying two recommendations together would switch overloads. Update the
  README to describe the additional checks.

## 1.0.0.54 - 2026-12-31
- Check C# var and explicit type preferences from .editorconfig
  Read the built-in, apparent and elsewhere preferences independently and
  report IDE0007 and IDE0008 with the severity and source of each preference.
  Use the semantic model already available for the selected C# files.
  Check that a change preserves the type and overload for locals, loops,
  out variables and deconstructions. Consider earlier suggestions together
  when checking a call. Skip uncertain advice and give a single CLI notice
  when the review lacks binding information.
  Cover the CLI and desktop review paths, changed lines, settings precedence
  and overload selection. Document the settings, examples and limits.
- Separate EditorConfig source tracking from C# style preferences
  Move section recognition, source-line marking and ordered lookup into
  EditorConfigLines. Keep the supported keys and option resolution in
  EditorConfigStyle so additional preferences can reuse the same file
  and line information. Existing style checks retain their locations
  and precedence.

## 1.0.0.53 - 2026-12-31
- Catch unnecessary constants beside array reads in selected C# files
  Treat element access as a runtime operation when deciding whether an
  expression can be constant. This lets CR19-1 report an unnecessary
  constant in a sum passed to a method declared outside the reviewed file.
  Exercise the same expression in named-file, staged and whole-repository
  reviews alongside the existing checks for required constants.

## 1.0.0.52 - 2026-12-31
- Fix three CR19-1 errors in selected C# file reviews
  Preserve a possible constant conversion through conditional and binary
  expressions when another file supplies a value. This avoids recommending
  a property that would break a byte return. Keep ordinary numeric returns
  reportable without reading other source files.
  Recognize file-local containing types when deciding whether a constant
  can be used outside the file. Match whole identifiers in inactive code,
  including escaped names and interpolations, so longer names, comments
  and string text no longer hide unrelated fields.
  Cover the conversion in named, staged and whole reviews and exercise
  file-local visibility and inactive references through the CLI.

## 1.0.0.51 - 2026-12-31
- Catch unnecessary private constants when reviewing C# changes
  Evaluate neededAsConstant for private fields whose uses can be resolved
  within the selected file. Reuse the file's semantic model so CR19-1 can
  report ordinary constants without loading the solution. Leave uncertain
  cases unjudged when the selected files lack the necessary context.
  Follow constant dependencies and preserve uses that require a constant,
  including enum conversions in lambdas and conditionals, narrow numeric
  conversions and interpolated string alignment. Keep the rule catalog and
  schema consistent with the analysis.
  Exercise the rule through named files, Git reviews and full-folder
  reviews, including a second source file that changes what can be proved.

## 1.0.0.50 - 2026-12-31
- Use a static property for the all_lower naming mode
  Keep compile-time constants for the four capitalization modes used as
  switch labels. Return the same value for all_lower from a get-only
  property because it reaches the default branches and needs no constant
  expression. This clears CR19-1 in full repository reviews.
- Check C# naming conventions from .editorconfig in CLI and desktop reviews
  Read explicit naming rules, symbol groups and styles from the settings
  that apply to each selected file. Choose one rule per name and report
  IDE1006 at its identifier with the winning rule, severity and source.
  Use the existing syntax trees and semantic models. Skip names required
  by an interface or override. Explain in the CLI summary when incomplete
  type information prevents a decision. Limit change reviews to identifiers
  on changed lines so a body edit does not surface unrelated names.
  Cover rule precedence, spelling, contracts and real Git review scopes in
  tests. Verify desktop settings navigation and SARIF locations. Document
  configuration, suppression and the limits of checking selected files.

## 1.0.0.49 - 2026-12-30
- Run platform checks once when a release is pushed
  Keep Windows, Linux and macOS CI on every branch push and pull request.
  Exclude the same v* tags that start release packaging so pushing main and
  its version tag no longer builds and tests the same commit twice.
  Other tag pushes still run CI. Packaging and publication are unchanged.

## 1.0.0.48 - 2026-12-30
- Keep the last complete download available while a new release builds
  Opt in to draft creation for CommitFence tags. Serialize release runs and
  publish only after the ten downloads, checksum list and signature on the
  draft match the signed build in name, state, byte count and SHA-256.
  On retry replace incomplete or stale assets only on the matching draft.
  Keep a newer release as Latest if an older build finishes later. Explain
  the draft requirement and verification step in the release instructions.

## 1.0.0.47 - 2026-12-30
- Remove unused SARIF path masking and explain uploaded diagnostics
  Delete the five-pass scanner, its path types and the unused repository folder option. Keep structured artifact URIs relative and escaped. Document that diagnostic text retains local paths so users can check it before sharing reports.
- Preserve diagnostic wording in SARIF reports
  Write the original messages, rule titles, justifications and coverage
  details so downstream readers can inspect exactly what the review said.
  Keep repository-relative artifact URIs and Git remote handling separate.
  Remove the report writer's dependency on local folder names.
  Replace masking tests with a decoded SARIF round-trip check and explicit
  location assertions. A real CLI run now preserves both paths in a compiler
  diagnostic and still reports an incomplete review with exit code 2.
- Verify the exact time shown when Check again finds nothing staged
  Set the existing test clock to 09:05 and then 14:07 across two
  successful checks in ReviewStagedTests. Compare the complete notes
  so a stale time or a 12-hour clock fails the test. This removes both
  regex assertions without changing the review screen.

## 1.0.0.46 - 2026-12-30
- List EditorConfig rules for the correct files across folders
  Anchor each section before expanding its alternatives, so a pattern
  such as {src/a.cs,b.cs} no longer includes dir/b.cs. Respect escapes
  and character classes when reading commas, braces and ranges.
  Replace regular expressions in SectionPattern with span-based matching.
  Check literal prefixes and suffixes directly and reuse a single buffer
  for all alternatives to avoid unnecessary work on large file lists.
  Cover root and nested paths, wildcard boundaries, character classes,
  literal brackets and independent alternatives in SectionPatternTests.

## 1.0.0.45 - 2026-12-30
- Spend less time finding private paths in SARIF diagnostics
  Use span searches in SarifPathRedactor to jump to possible path starts
  instead of running a matcher at every character. Keep the five passes
  in their existing order so overlapping paths are still masked.
  Pin the output for four overlapping combinations of quotes, network
  shares, drive names, Unix paths and file URIs. Windows and Linux
  returned identical results to the previous scanner on each platform.
- Reduce temporary string allocations when writing large SARIF reports
  Prepare both separator forms of each local folder once in SarifPaths.
  Reuse the immutable replacement entries for each message, applying the
  repository before other folders and each longer folder before its parent.
  Cover overlapping roots, mixed separators, bare folders and repeated
  calls with the same report. The two CLI workloads produced identical
  SARIF before and after on Windows and Linux.
- Hide private paths in SARIF diagnostics that list multiple files
  Check whether a semicolon or comma inside a file URI, drive path or
  network path introduces a recognizable list. Let the ordered redaction
  passes handle the following items without consuming their path prefixes.
  Keep ambiguous groups masked together when splitting could disclose a
  filename fragment, including a numeric suffix after a literal separator.
  Exercise mixed Windows and Unix paths, file URIs, embedded spaces, literal
  separators and diagnostic positions with exact SARIF message assertions.

## 1.0.0.44 - 2026-12-30
- Hide network paths in SARIF messages that contain multiple paths
  Replace five regular expressions with ordered span scans for quoted paths,
  file URIs, Windows drives, network shares and Unix paths. Keep project
  root rewriting and authored message handling separate.
  Stop Windows folder matching at prose boundaries and leave both slashes
  of a following network path available to the next scan. This preserves
  diagnostic locations and words between paths while hiding the server.
  Cover mixed paths in both orders, a semicolon-separated list and a file
  URI beside an HTTPS link with exact SARIF message assertions.

## 1.0.0.43 - 2026-12-29
- Keep the folder review heading in sync with its filter after a failed rerun
  Choosing or clearing a rule while a folder review runs updates the files
  and counts together. A failure used to put back the original heading even
  when the files had changed. Restore the previous verdict only when the
  selection still matches, and show the error on the resulting page.
  Exercise both filter actions during settings failures and unexpected
  errors. Check the listed paths, heading, counts and recovery banner.

## 1.0.0.42 - 2026-12-29
- Keep the active Review screen steady when another review finishes
  Save a completed review directly to its own mode when the user has moved
  away. This avoids briefly replacing the visible verdict, files and rule
  counts. Restore folding and filtering when the user returns.
  Move result construction into ReviewResultPresenter and hold copy and fix
  actions for the previous unstaged result in UnstagedRerun. Keep a single
  path for applying visible state, derive the fold label from its groups
  and use the same unstaged ready state from the start.
  Exercise late unstaged and folder completions through property changes,
  then verify folding and filtering on the returned page.

## 1.0.0.41 - 2026-12-29
- Show the configured architecture without obsolete saved judgments
  Remove the saved structure result store, serializer and review plumbing.
  No current analysis produces these judgments. The CLI and desktop now
  read the structure settings directly and leave existing data on disk.
  Remove stale verdicts, breach overlays and the ARCH001 navigation special
  case. Keep layer editing, diagram routing, ordinary history and the
  explicit reporting of checks that cannot run.
  Remove tests that manufactured stored judgments, move the remaining
  diagram helper to test support and refresh the Architecture illustration.

## 1.0.0.40 - 2026-12-29
- Verify quiet reviews and Git pushes with real rule findings
  Replace six cases that never supplied a style diagnostic with one C#
  range test. It verifies that quiet hides the IDE0036 suggestion while
  TEAM010 still blocks. Remove the unused strictness case class.
  Extend the Git test to fix only the rule violation in the renamed file.
  Require the hook and range review to check one file and pass even though
  the consumer still calls a missing method. Verify the remote advances.

## 1.0.0.39 - 2026-12-29
- Run the Git review checks with the .NET 11 SDK alone
  Remove the .NET 9 SDK installation from the Windows, Linux and macOS
  CI workflows and drop the targeting-pack check that skipped the Git
  test on machines with only .NET 11.
  Exercise a real rule violation in a renamed file. Verify the push hook
  rejects it without moving the remote and the range review reports the
  same finding at the same location. An empty report now fails the test.

## 1.0.0.38 - 2026-12-28
- Remove the unused multi-file finding filter
  FileReviewer filters findings one changed file at a time. Delete the
  unused ReachFilter.Keep overload, its private IsKept helper and the
  remarks that described the multi-file behavior.
  Remove the only test that called the overload and narrow the summary
  of WholeFindingsTests. The live filter, path lookup and handling of
  compiler diagnostics are unchanged.

## 1.0.0.37 - 2026-12-28
- Reduce allocations when C# reviews encounter repeated references
  Create the target, type and assembly properties once per usage group
  in ArtifactWalker. Reuse immutable flags and empty values through a
  readonly UsageProperties helper. Each occurrence keeps a separate
  seven-element array with its own call details in catalog order.
  Verified Windows and Linux review results against the same input,
  including mixed calls and references to the same target.
- Skip .git, bin and obj folders automatically in every review
  Apply built-in directory exclusions alongside the saved patterns for
  folder, named-file, staged, unstaged and commit reviews. Skip tracked
  files there too. Match whole path segments below the repository root
  using the platform case rules so a checkout beneath bin is still read.
  Keep the original target for linked folder reviews and check whether
  the settings path itself goes through a link. Ordinary named files
  still avoid a Git lookup. Use the same exclusions in C# source discovery
  without settings.
  Document the defaults and cover tracked files, links, casing and the
  repository boundary. Move project diagnostics fixtures to src so the
  tests continue to exercise project analysis.
- Avoid resolving the same C# name twice during review
  UseCollector now asks Roslyn for the symbol once per simple name and
  passes it to both the usage and constant collectors. This removes
  duplicate semantic work while retaining the C# binding overload,
  cancellation, using-directive handling and fixed-buffer fallback.
  The ordered findings matched across the full source sample and the
  targeted alias and constant examples.

## 1.0.0.36 - 2026-12-28
- Reduce peak memory during whole-folder C# reviews
  Evaluate rules as each file finishes its existing parallel walk so the
  review can release intermediate analysis data while other files run.
  Keep findings in path order with each file's style findings last.
  Retain constant references and chains across files. When a rule asks
  whether a field must be constant, defer files declaring constants until
  the folder has resolved those references. Cover a three-file dependency
  chain and an unused constant through the CLI.

## 1.0.0.35 - 2026-12-28
- Reduce allocations when C# reviews encounter the same symbol repeatedly
  Look up the enclosing member and target in a per-file dictionary before
  building a string key. Reuse the existing locations for repeated uses.
  Keep the sorted text lookup for new pairs so that distinct symbols with
  the same description still group together. Record every position and
  preserve the order of findings, including the handling of tuples.
- Reduce memory use during reviews by sharing immutable values
  Reuse the two Boolean PropertyValue instances when recording rule facts.
  Use an empty array for artifacts with no dependent source spans so each
  such artifact no longer needs its own empty list.
  Keep the value comparison and reach behavior unchanged. Full-folder
  reviews produced identical reports across the measured runs.

## 1.0.0.34 - 2026-12-28
- Reduce memory use and startup time for C# reviews
  Build Roslyn compilations directly from the captured source texts and
  SDK references. Remove the Workspaces dependency and its service setup
  from the shared analysis library used by the CLI and desktop app.
  Parse folder sources in parallel while preserving their order. Reuse
  the declaration compilation when adding global usings and keep named
  files isolated. Preserve script handling and the model used by fixes.
  Remove workspace disposal from the callers and tests. Keep all existing
  assertions for file identity and reference resolution.

## 1.0.0.33 - 2026-12-27
- Install .NET 11 before updating the CommitFence CLI
  The CLI now uses the installed .NET 11 runtime on Windows, Linux and macOS.
  The .NET 11 SDK includes that runtime. Install it before updating, including
  on machines that use Git hooks or the CLI shipped with the desktop app.
  Earlier updaters can replace a working CLI without checking for .NET 11.
  The desktop app itself still includes its runtime.
  Ship one smaller single-file CLI per platform. The CLI in the desktop
  download is the same binary. Both installer scripts verify the signature
  and checksum and start the downloaded program before replacing files.
  If you installed the separate lightweight Linux CLI, run
  scripts/install-commitfence.sh --dir <existing-folder> once without
  --lightweight. Future updates select the standard download for the
  platform the CLI was built for and the contents of its install folder.

## 1.0.0.32 - 2026-12-27
- Honor saved folder exclusions in every review
  Apply excludeFolders to named files, staged and unstaged changes, pushes
  and revision ranges, including Git hooks and desktop reviews. Keep the
  existing folder review behavior and report how many files were left out.
  Apply the selection before reading patches, retrying binary diffs as text
  or checking Git filters. Preserve failures on included paths and unresolved
  index entries. Ignore changes to excluded generated files during review.
  Resolve named-file exclusions from the invocation repository even when
  settings live elsewhere. Check supplied paths before Git maps junctions
  to their targets, and check resolved paths too. Keep external files in scope.
  Update CLI help, settings output, the schema and README. Exercise the
  selection and error cases with real Git and CLI regression tests.

## 1.0.0.31 - 2026-12-27
- Read each named C# file once so findings match the quoted source
  Give analysis the text already read by Core, including the first file
  of a project, subsequent files sharing a compilation template and files
  without a usable EditorConfig session. Keep the real path for project
  resolution and diagnostics. Preserve the configuration error when a
  style check cannot run.
  Exercise saved or deleted files after capture and verify the no-style
  path uses the supplied text. All 908 benchmark runs matched their
  reference output. Against 1.0.0.30 the combined changes allocated about
  6.6 MB less for 100 files in one project but used about 2-3% more CPU.
  The CPU cause is unresolved. No elapsed-time improvement was confirmed.
- Keep C# reviews consistent through one analysis API
  Move the artifact catalog, project and solution reader, source syntax
  reader and EditorConfig session into CF.Analysis. Let the C# plug-in
  request only the operations it needs and remove its assembly-wide
  access to internals. Keep syntax diagnostics, rule applicability and
  per-review style state with their implementations.
  Exercise the real style factory through IEditorConfigReview. The full
  Windows and Linux suites passed, and the catalog and all 47 CLI cases
  matched the original output.
- Keep project and compiler-warning rule definitions together in C# analysis
  Move ProjectType and CompilerWarningType into CF.Analysis alongside the
  other C# catalog definitions. Update the language and project reader to
  use them there, reducing the plug-in's reliance on analysis internals.
  The available properties, display order and rule descriptions stay the
  same. The catalog output matched byte for byte and all 195 integration
  tests passed.

## 1.0.0.30 - 2026-12-27
- Reduce temporary allocations when checking code against rules
  Read properties, property names, artifacts and conditions by index in
  Artifact.FindProperty, RuleJudge.HasEveryProperty, RuleEvaluator.Evaluate
  and RuleEvaluator.AllHold. Iterating the lists through IReadOnlyList
  created a boxed enumerator on each nonempty pass. The four loops keep
  the same order, first match and early exits.
  The 100-file CLI benchmark allocated 37.8 MB less per review across
  26 paired rounds with identical output. Windows and Linux x64 builds,
  format checks and Release test suites passed.
- Reduce allocations and reuse C# project setup when reviewing named files
  Keep a compilation template for each project within a single named-file
  review. Dispose the first workspace and remove the reviewed source before
  reusing its project references and generated imports. Bind each subsequent
  file independently so aliases and partial declarations cannot leak between
  files. Leave folder and Git reviews on their existing paths.
  Join usage keys directly when they contain no reserved characters. Escape
  the entire key with one builder otherwise, preserving exact separators,
  encoding and ordinal order.
  Check key encoding and ordering, and run the CLI against interleaved files
  from projects with different implicit imports. Verify the exact locations
  and coverage, including isolation from sibling aliases and partial types.
- Avoid recommending lambda changes that select a different operator
  Check the delegate and the selected user-defined operator before
  suggesting IDE0053. For compound assignments, account for instance
  operators inherited from base classes. Skip the suggestion when an
  unresolved or partial type leaves the choice uncertain.
  Skip the body analysis pass when no body style is enabled. Exercise
  the real checker in the conversion test, check exact lambda matches
  and verify IDE0061 with only the local-function preference enabled.

## 1.0.0.29 - 2026-12-25
- Report expression-body preferences in CLI and desktop C# reviews
  Run the configured .editorconfig checks on each selected file using its
  existing Roslyn model. Merge folder findings in source order and report
  an unresolved lambda binding once per review. Keep the displayed location
  separate from the body range used to narrow Git changes.
  Cover staged and working settings, nested preferences, diagnostic severity,
  body-only edits and desktop rule origins. Use spans in the declaration test
  helper. Document the supported IDs, language requirements and the cases
  where a safe conversion cannot be established.
- Check C# expression bodies without changing which delegate a lambda selects
  Add the declaration, property, indexer, event and accessor checks for
  eligible one-statement bodies. Give the owning property or indexer
  precedence so a single getter does not produce competing suggestions.
  Use the existing semantic model for lambdas that need binding evidence.
  Suppress suggestions that could change an inferred delegate or overload,
  including implicit arrays and conditional calls on partial receivers.
  Cover each handler with focused compiler-backed tests. The next change
  connects these checks to the file review.
- Read C# expression-body preferences from .editorconfig
  Resolve the eight explicit preferences and their nine diagnostic severities
  for each file, including separate operator and conversion settings. Preserve
  the priority of eligible property and indexer conversions over accessors.
  Add shared checks for language support, conditional directives and single-line
  expressions. Keep diagnostic locations separate from the code that must
  intersect a change. Cover the settings and syntax decisions with focused tests.
  This prepares the checks for the individual declaration and lambda handlers.

## 1.0.0.28 - 2026-12-25
- Check C# namespaces, using placement and modifier order from .editorconfig
  Report IDE0160 and IDE0161, IDE0065 and IDE0036 in CLI and desktop reviews.
  Resolve each file's active preferences alongside IDE2000 and reuse the syntax
  tree already being reviewed. Keep the source setting, severity and precise
  changed-line reach without starting dotnet format or loading a solution.
  Keep language evidence per project when files share a compilation. Only
  suggest file-scoped namespaces when each target supports C# 10 or later.
  Account for conditional and custom target imports without extra file reads.
  Cover nested settings, Git snapshots, partially staged changes, mixed target
  frameworks, folder exclusions and desktop navigation to the setting. Document
  severity precedence and which copy each review reads.
- Check EditorConfig paths against Git’s repository root in linked checkouts
  Git resolves a symlink in a temporary checkout before reporting its root. Use that root for tree reads and for the expected desktop navigation paths so Linux and macOS tests compare the actual repository paths. Keep exact settings file and line assertions and the missing-tree check.

## 1.0.0.27 - 2026-12-24
- Check for consecutive blank lines using the reviewed file’s EditorConfig settings
  Run IDE2000 on the C# syntax tree CommitFence already has. Resolve the
  applicable ancestor configuration for each selected source and reuse it
  during the review without loading a solution or starting dotnet format.
  Use the index or Git tree for stored changes and the working folder for
  disk reviews. Apply severity, strictness, allow comments and changed-line
  reach to the result. Keep team findings when a style setting is invalid
  and identify which file could not be checked.
  Keep the effective setting with each finding across revisions. Let the
  desktop open its precise file and line for local reviews and identify
  the stored version for Git findings. Cover the detector, configuration,
  review modes and desktop navigation with focused tests.

## 1.0.0.26 - 2026-12-22
- Match rule paths and module selectors directly without regular expressions
  Compare literal prefixes and handle both directory separators. Track
  possible path offsets for wildcard patterns so single stars stay in a
  folder and recursive patterns can match zero or more folders.
  Exercise nested folders, single-character matches, literal punctuation,
  case sensitivity and module selection in six focused tests.
- Read EditorConfig diagnostic settings without regular expressions
  Parse section headers, property separators and diagnostic IDs directly
  with character spans. Keep each setting in file order with its original
  spelling, source lines and comments for the Rules screen and CLI.
  Cover section boundaries, titles and empty values in FileRulesTests.
  Verify all 63 diagnostic entries against the repository settings.

## 1.0.0.25 - 2026-12-22
- Read changed lines directly from Git diff headers during reviews
  Parse both ranges from the existing character span before updating the
  file. Treat omitted counts as one and keep zero-length new ranges as
  removal points, including deletions at the start of the file. Use checked
  arithmetic when reading line numbers and computing range ends.
  Remove the generated regular expression and per-header string conversion.
  Check a patch with four hunks for the exact inserted and replaced lines
  and the positions of both deletions.
- Include GitLab and Azure SSH remotes in review reports
  Parse Git's host:path syntax directly so a lowercase s in the host or
  at the beginning of a path no longer prevents reporting the repository.
  Keep credentials out of URLs, retain explicit ports and omit local paths.
  Escape literal remote path characters in SSH URLs so repository names
  with a hash or a Windows path survive the conversion. Exercise the public
  address used by SARIF for these cases.
- Keep quoted hook commands and shortened paths readable in desktop reviews
  Read command separators outside quoted text and keep closing braces with
  the exit command. Recognize drive and Unix paths in review explanations,
  keeping their last two components without changing nearby punctuation.
  Replace both regular expressions with direct text scans. Check displayed
  rows with an indentation prefix and paths mixed into explanations.

## 1.0.0.24 - 2026-12-22
- Simplify how CommitFence reads SDK information, rules and release notes
  Replace eleven regular expressions with direct text checks. Read diagnostic
  IDs and analysis levels, preserve SDK paths with spaces, recognize preview
  versions, and count EditorConfig severity settings in Doctor.
  Use whole words when showing rule properties and emphasizing exemption
  counts. Identify numbered TEAM rules from their prefix and digits. Keep
  link labels in both plain and styled update notices.
  Check these behaviors in focused tests and verify the Git review test
  recognizes a real finding at the expected source location.

## 1.0.0.23 - 2026-12-22
- Speed up C# reviews of large nested initializers
  Repeated semantic queries for individual names forced Roslyn to bind the
  surrounding initializer many times. Bind directly written creation types,
  their direct type arguments and keyword casts in type context. Resolve
  reduced extension method names from their invocation.
  Collect each written use once, retaining its spelling and source location.
  Continue collecting resolved calls independently and leave ordinary names
  on the constant and usage paths.
  Check the six written locations in a nested initializer and verify that a
  missing type produces no written use.

## 1.0.0.22 - 2026-12-21
- Check current review behavior without requiring obsolete or broken output
  Remove tests that pinned private enum numbers, invented a review kind,
  duplicated folder setting checks or required defects in generated C#.
  Keep the actual keyboard order, scope defaults, per-review state, settings
  round trips and CLI finding locations covered.
  Use a normal team rule ID for insert and copy and name the surviving tests
  for what they verify in the CLI and desktop.
- Leave custom review hooks untouched and use one prompt API across the CLI and desktop
  Recognize the hook command installed by CommitFence. When a custom command
  already reviews the same hook, ask for manual setup so the review does not
  run twice. Check the exit guard and Git LFS directly without regexes.
  Require prompt callers to supply the review scope. Remove the three
  superseded overloads, the dictionary lookup and the boolean condition API.
  Check prompt text and clipboard contents independently, including unnamed
  scopes, and exercise setup with active and commented hook commands.
- Require link checks and staged and unstaged services in every review setup
  Remove the constructors and null paths that let reviews treat links as
  ordinary files without asking the file system. Require the unstaged
  reviewer and staged finder, and return the finder’s own Git diagnostics.
  Use the same file system for analysis and link checks in review tests.
  Share folder exclusion setup and exercise the real command composition.
  Remove the missing-service simulation while retaining direct coverage
  of the tree resolver rejecting unstaged changes.
- Require review and settings services to implement every current operation
  Make named source analysis and folder exclusions mandatory so an incomplete
  implementation fails to compile. Require file system, language, toolchain,
  clock and product information operations at the same boundary. Production
  already supplies each operation.
  Update the test services to describe what they support explicitly, including
  link answers, file access observations and folder exclusion changes. Remove
  the test that simulated an analysis service missing the required operation.
- Remove release history from the rule catalog and settings reference
  Use the ordinary syntax and semantic property factories across the
  C# catalog. Remove RuleVersion and the unused feature version constants
  and factories. Preserve current rule names, descriptions, allowed values
  and file, project and build requirements.
  Update the README examples and schema descriptions to match settings
  saves. Explain the optional minimum a team supplies, including how a
  review applies the highest requirement across shared files. Leave the
  published schema constraints unchanged.
- Keep the repository's chosen version requirement when saving settings
  Stop inferring minimum releases from rules, shared settings, schema
  metadata and folder exclusions. Full writes preserve an explicit
  requirement. Strictness and structure edits touch just their own keys.
  Remove the unused version calculation and rule service methods.
  Doctor still checks the installed program against the declared minimum
  and reports local settings errors with their line and excerpt.
  Reviews still enforce explicit requirements in shared files.
  Exercise these behaviors through settings commands and Doctor.
- Verify the conditions saved by current rule commands
  Check the target, comparison and stored value when the CLI creates rules
  for C# properties, layout and project settings. Check the compiler
  warning rule's action after the settings are read back.
  Remove tests that checked only which release introduced a feature.
  Keep the rule evaluation and editing checks in place before changing
  the settings writer. This commit changes tests only.
- Exclude generated folders from whole-repository and desktop folder reviews
  Save repository-relative folder exclusions with settings exclude-folder,
  list them with settings show and remove individual patterns with
  settings include-folder. Support both exact paths and any-depth folder
  matches. Keep explicit files, change reviews and Git hooks unchanged.
  Filter listed and resolved paths before review and prune C# source
  discovery so excluded code stays out of folder analysis. Report the
  exclusion count separately from links in text and SARIF.
  Preserve exclusions across settings saves and require the first supporting
  release for nonempty lists. Document the commands and schema and cover
  matching, persistence, other review scopes and CLI and desktop parity.
- Keep Lefthook diagnostics working without YAML regular expressions
  Read top-level extends and remotes keys directly. Count plain and quoted
  use_stdin keys in block and inline entries, skipping comments and quoted
  values. Continue to allow the one input key owned by CommitFence.
  Cover the supported forms, escaped quotes, comments, CRLF, lookalike
  keys and competing input with 35 focused test cases. Leave shell hook
  detection and SARIF path handling unchanged.
- Keep the published settings schema for external tools and remove schema validation
  Remove the test-only JSON Schema interpreter and its positive and negative
  fixtures. Retire the catalog comparison, the test-only generator and the
  CF_WRITE_SCHEMA switch so test runs never generate or check the published file.
  Keep the existing settings metadata round-trip test separate. The app and CLI
  continue to check settings through their normal reader and preserve $schema
  and requires when saving. Leave the published JSON Schema unchanged.
  Show how to manage rules through the Rules screen or the CLI and illustrate
  the two additional rule commands with the settings they actually save.
- Block C# regular expression usage in the shared team rules
  Add NO-REGEX to team/commitfence.json. Match resolved types in
  System.Text.RegularExpressions so constructors, members, aliases
  and generated regex attributes are covered. Keep all previous rules
  and project overrides unchanged.

## 1.0.0.21 — 2026-12-12

### Smaller Linux x64 command line

- Choose `commitfence-cli-linux-x64-lightweight.tar.gz` for a smaller download on machines with the .NET 11 runtime.
  If you have the .NET 11 SDK, you already have the runtime. Both CLI editions use the same commands and rules
  and need Git and the .NET SDK reference assemblies to review C# changes.
- Run `sh scripts/install-commitfence.sh --lightweight` on Linux x64. The installer checks the signed download
  and starts the program before replacing an existing installation. Without the flag it installs the standalone CLI.
- Run `commitfence update` to keep your chosen edition. If a release lacks the lightweight archive, your copy
  stays in place. Install the CLI separately from the desktop app, which updates as a bundle.

### Downloads

| Download | Contents |
|---|---|
| `CommitFence-*` | Desktop app with the CLI for Windows, Linux or macOS |
| `commitfence-cli-linux-x64-lightweight.tar.gz` | Linux x64 CLI using the installed .NET 11 runtime |
| Other `commitfence-cli-*` packages | Standalone CLI with its own runtime |
| `SHA256SUMS.txt`, `SHA256SUMS.txt.sig` | Checksums and their signature for all packages |

---

## 1.0.0.20 - 2026-12-11
- Show complete rule conditions and keyboard focus on desktop copy buttons
  Let the condition value use the available width and expand its token vertically.
  This keeps every method in long rules such as CR15-2 visible when a finding is
  opened at narrow or wide window sizes.
  Allow the shared copy control to draw the keyboard focus outline outside its
  bounds. Cover wrapping, individual oversized names and the visible focus ring
  after tabbing from Run in the real Avalonia layout.

## 1.0.0.19 - 2026-12-10
- Keep the unstaged review action and inspected files accessible at both widths
  Keep keyboard focus on the toolbar Run button and identify the previous result
  during a rerun. Put the file disclosure below the verdict in the narrow view.
  Use ordinary text for file recovery reasons and label unchecked file rows.
  Exercise the responsive states, focus transitions and failure paths on native
  Avalonia controls. Separate the screenshot walk, fixtures and layout assertions
  into focused test helpers and retain the eleven states at both supported widths.
- Distinguish unchecked source files from an incomplete unstaged review
  Give scope failures their own internal identity so a discovery error never appears
  as an inspected filename. Preserve CLI coverage reporting and distinguish an
  actual file called "review scope".
  Keep the desktop run action in the toolbar and expose the working-copy facts,
  the previous result time, and file-specific recovery wording. Cover scope-only,
  mixed and real-file failures, including both supported window sizes where relevant.
- Identify the previous desktop result while unstaged changes are reviewed again
  Keep the toolbar steady, align file counts when a new file is present, and distinguish skipped coverage from rule severity. Keep Git terms intact and display the previous review time beside paused actions.
  Use real repository rule examples in native keyboard and layout regressions at narrow and wide widths.
- Pause copying and fixing retained findings during an unstaged rerun
  Identify the previous result by its saved review time and disable both prompt-copy commands and the finding fix until the new review finishes. Direct command calls honor the pause. Restore actions on failure or when the user returns to another scope.
  Exercise delayed success, failure, initial review and scope changes with six desktop command tests.
- Show progress during pre-staging reviews in either desktop layout
  Use the existing indeterminate progress track and preserve keyboard focus and button placement. Keep unstaged errors with their review and clear legacy banners when changing choices. Verify the visible measurements and switching behavior in the desktop tests.
- Explain how to review and fix working changes before staging
  Describe the desktop and CLI entry points, the Git index comparison, changed-element and file-wide rules, and exit codes for automation. Show how to preview a whole-file fix, apply it, then stage and verify only the intended work.
- Keep the pre-staging review button in place while it runs
  Show what the working-copy review is doing, use neutral rule counts, and mark new files in the results list and accessibility labels. Route late errors to the review that produced them.
  Test held runs at both widths, keyboard focus, repeated activation, and switching review scope during errors.
- Verify matching CLI and desktop results for unstaged changes
  Compare the findings surfaced by the normal Review command and the CLI executable on the same working copy. Assert paths, lines, severities, rule IDs, coverage, and the blocking verdict for a partly staged file and a new file.
  Exercise an unresolved merge conflict on both surfaces and verify that they identify the failed scope before reviewing any files.
- Verify the pre-staging workflow with the CommitFence executable
  Exercise partly staged methods, new files, intent-to-add, warnings, invalid settings and unresolved conflicts from disposable repositories. Check the text, prompt and SARIF reports and verify that git add transfers the applicable findings between review scopes.
  Hash working files, index, refs and objects around each unstaged review. Account for requested report output separately.
- Review unstaged changes from the desktop before staging files
  Add the fourth scope to the keyboard-accessible Review selector. Run the shared working-copy review on demand, keep its results when switching scope, and show captured source time, new files and reasons for incomplete coverage.
  Adapt the bar at narrow widths and test explicit Run, keyboard navigation, late results, and the existing staged choice.
- Run pre-staging reviews through the production review service
  Resolve the repository and hold the review lock while judging confirmed working files against the active Git index. Return the unstaged scope and repository on incomplete results and avoid push history or revision metadata. Exercise real service composition, CLI exit codes and partially staged files.
- Report incomplete when a Git filter can move unstaged source lines
  Check attributes on changed tracked sources before returning hunk ranges to the reviewer. Name the affected paths and active filter when working-copy coordinates cannot be trusted. Cover a real line-sorting filter, ordinary edits, inactive filters and CRLF in Git repositories.
- Review only confirmed unstaged working files
  Capture Git-selected working sources under their real paths, validate the discovery again, and judge changed artifacts with working-copy settings. Report failed reads or unstable files, including files appearing during capture, without concealing blocks in other verified files. Cover path containment, partial staging, confirmed additions and empty reviews.
- Run unstaged desktop reviews through the shared review service
  Route an explicit unstaged run once without push or staged lookups. Present empty, clean, warned, blocked and incomplete verdicts from the shared outcome, including failed coverage alongside a blocking finding. Preserve the settings banner and rerun behavior.
- Identify unstaged reviews in text, agent prompts and SARIF
  Report working-copy scope and repository-relative file locations without attaching a commit or tree revision. Preserve outcome, exit codes, file-output behavior and existing report formats for other scopes.
- Remember which files were new when an unstaged review ran
  Carry paths from confirmed Git additions into an immutable result lookup. Preserve existing modes and keep later runs or subsequent staging from changing an earlier result. Cover mixed changes, empty discovery and lookup stability.
- Accept the unstaged scope in the review command
  Parse --unstaged as a distinct review scope, route it to the shared review service and document it in command help. Check supported formats and options and reject conflicting scope combinations with usage exit code 3.
- Apply working-copy settings during unstaged reviews
  Validate changed repository settings and honor explicit overrides, shared rules and minimum program versions. Apply exemptions from captured source and resolve rule metadata at the repository root.
- Discover new and tracked files for an unstaged review
  Combine tracked patch ranges with nonignored untracked files against one active Git index. Stop on an unmerged index, preserve repository boundaries and detect observed changes during discovery. Cover unborn repositories, alternate indexes, partial staging and read-only operation in real Git repositories.
- Show unstaged findings against the captured working copy
  Identify the reviewed source in desktop findings and prompts, preserve stale-file checks for fixes, and count the files with findings for an unstaged review. Cover captured excerpts, scope labels, file changes and prior review modes.
- Judge captured working files with their real name and folder
  Analyze captured text as one regular C# source document at its original path, preserving project context, filename rules and parse failures without reopening the file. Keep findings, allow comments and excerpts tied to the same source. Cover changes on disk, removal, file-sensitive rules and existing review entry points.
- Read tracked unstaged changes without writing the Git index
  Compare the active index to working files using Git plumbing, retain exact unstaged hunks and removal points, and omit unchanged or mode-only inputs. Respect nested repository boundaries while recognizing an ordinary file replacing a gitlink. Cover alternate index, partial staging, binary attributes, conflicts and timestamp-only saves in real repositories.
- Keep desktop unstaged review results independent of other reviews
  Add a fourth review kind and give it a dedicated pre-run state, saved result and scope labels. Verify that switching between push, staged, folder and unstaged reviews preserves each result.
- Describe unstaged findings and captured source in agent prompts
  Allow a caller to identify a working-copy review when formatting findings or full results. Name the unstaged scope in success and incomplete messages and preserve the wording of existing scopes. Cover the new wording and legacy defaults.
- Add the unstaged review scope, discovery port and scoped results (T-271 wave 1A)
  The review of unstaged changes gets its contract; no entry point uses it yet.
  - ScopeKind gains Unstaged, appended after WholeFolder so the values of
  Push, Staged, Range and WholeFolder stay 0 to 3.
  - ReviewScope.ForUnstaged(): never quick, RecordsHistory false, no revisions
  or target path.
  - IUnstagedChanges (Core/Ports): Read(RepositoryLocation, Func<string,string>
  languageOf) returns one discovery against the active index. It only reads.
  An unmerged index or an incomplete listing comes back as a failed list;
  GitException or TimeoutException from a git that cannot run counts as a
  failed discovery for the caller.
  - UnstagedChangeList (Core/Changes) holds the discovery: ChangedFile entries
  in ordinal path order, each path once (first kept), with Added = exactly one
  whole-file range, Modified = the patch ranges (never whole file), Deleted =
  no lines; Renamed, empty, absolute or folder paths are refused. It carries
  the index identity, a fingerprint per path, notes, and the failure with the
  unmerged paths. IsConsistentWith and PathsThatDifferFrom compare a discovery
  taken before reading the files with one taken after.
  - ReviewResult.Scope (ScopeKind?, null by default) and ReviewedWorkingCopy say
  what a result was about. ReviewRun.Scope carries it into the result; for
  Unstaged the result names no tree, base tree or commit, and a run with
  nothing reviewed says "No unstaged change to review." and passes.
  - UnstagedContractTests cover the existing scope values and defaults, results
  without scope, a staged run keeping its tree, the empty unstaged result, the
  list's order, shape checks, failures and consistency.
- Version 1.0.0.18: rules show says plainly when other lines set a rule for some files
  VERSION is 1.0.0.18 and CHANGELOG.md has its section.
- rules show says plainly when other lines set a rule for some files
  The status of rules show, for a rule of .editorconfig that other sections set for some paths, now names what the main setting does for all files of the language, then how many other lines set the rule for some files, for example "blocks for all C# files; 2 other lines set it for some files". The lines block under it lists those lines.
  The main setting reads the same way whatever it is: blocks, warns, off, off under the current strictness, the rule's own default, or not understood. A rule with no main setting reads "not set for all C# files; 2 lines set it for some files".
- Version 1.0.0.17: a whole review reads each project's files with its own usings
  VERSION is 1.0.0.17 and CHANGELOG.md has its section.
- A whole review reads each project's files with its own usings, and the build files as MSBuild picks them
  When the projects of a reviewed folder add different global usings, each group of files whose projects add the same ones
  is now judged in its own reading of the whole folder with those usings. A call to a method declared in another file of
  the same project resolves in every project, so a usage rule on that method finds it, and every file is among the files
  the whole review reads. A file of another project that declares, at the top level, the name an alias of the group gives
  is left out of that group's reading, so the alias still resolves.
  The items of a Choose are those of the branch MSBuild picks when it reads the properties, even when a later property
  changes what the branch's condition would say.
  Directory.Build.targets is not read for a project that sets ImportDirectoryBuildTargets to false, in the project or in
  Directory.Build.props. When that switch cannot be told without building, the project is read with no usings and a note
  says so. ImportDirectoryBuildProps set in a project changes nothing, as in MSBuild, which imports Directory.Build.props
  before the project.
  Directory.Build.props and Directory.Build.targets are recognised by their names as the file system compares them: in any
  case on Windows, exactly on Linux and macOS, where MSBuild does not read directory.build.props.
  A project that imports a file the review does not follow now always gets the note naming the import, also when the
  project sets no using of its own, so a reader knows the usings it may get from that file are not read.
- Version 1.0.0.16: a review reads the usings a project's build adds
  VERSION is 1.0.0.16 and CHANGELOG.md has its section.

What changed in each published release of CommitFence, newest first. Each section is also the text of that release on
GitHub, with its downloads.

## 1.0.0.18 — 2026-12-05

### `rules show` for a rule some lines set for some files

- **The status of a rule of `.editorconfig` that other lines set for some paths names the main setting, then how many
  other lines set it:** `blocks for all C# files; 2 other lines set it for some files`. The `lines:` under it list
  those lines. A rule whose main setting is `default` or a word the product does not understand says so, and a rule
  with no setting for all files reads `not set for all C# files; 2 lines set it for some files`.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.17 — 2026-12-04

### A whole review reads each project's files with its own usings

- **When the projects of a reviewed folder add different global usings, each group of files whose projects add the
  same ones is judged in its own reading of the whole folder, with those usings.** A call to a method declared in
  another file of the same project resolves in every project, so a usage rule on that method finds it. In 1.0.0.16
  the files of every group but the largest were judged one at a time, and such a call was missed. A folder of two
  projects of 300 files each is reviewed in about 1.6 s, against 2.4 s in 1.0.0.16.

### The build files as MSBuild picks them

- The `<Using>` items of a `<Choose>` are those of the branch MSBuild picks when it reads the properties, also when a
  later property changes what the branch's condition would say.
- `Directory.Build.targets` is not read for a project that sets `ImportDirectoryBuildTargets` to false, in the project
  or in `Directory.Build.props`. When the switch cannot be told without building, the project is read with no usings
  and a note says so.
- `Directory.Build.props` and `Directory.Build.targets` are recognised by their names as the file system compares
  them: in any case on Windows, exactly on Linux and macOS, as MSBuild finds them.
- A project that imports a file the review does not follow gets the note naming the import also when it sets no
  using of its own, so a reader knows the usings it may get from that file are not read.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.16 — 2026-12-04

### A review reads the usings a project's build adds

- **A review reads the global usings the build of a project adds, as `ImplicitUsings` and `<Using>` items give
  them.** In a project made by `dotnet new`, a file that writes `DateTime.Now` with no `using` of its own resolves,
  so a usage rule on `System.DateTime.Now` finds it in `review --files`, `review --all`, `review --staged`, a review
  of what is pushed, `rules try` and `fix`. In 1.0.0.15 such a file did not resolve and the rule found nothing.
- The usings are read from the texts of the build files, in the order MSBuild imports them: the nearest
  `Directory.Build.props`, the project file and the nearest `Directory.Build.targets`, never above the repository's
  folder. The SDK's own list is read from the installed .NET. Nothing is built.
- Conditions on the target framework, on `ImplicitUsings` and on the properties these files set are read as MSBuild
  reads them. What cannot be told without building gives fewer usings, and the review, `rules try` and `fix` say so
  in a note naming the file and the element. A project that imports a file the review does not follow gets no global
  using, and a note says so. A project with several target frameworks gets the usings every one of them gets.
- A review of what is staged, committed or pushed reads the build files as the reviewed tree holds them.
- A whole review reads together the files whose projects add the same usings. A file of a project that adds other
  usings is judged on its own with its own project's usings, so one project's aliases never change what another
  project's code means.

### Fixes

- **A fix leaves alone an attribute's argument whose text the attribute's constructor receives.** An attribute
  whose constructor has a parameter marked `[CallerArgumentExpression]` keeps the text of the argument that
  parameter names. A fix leaves such an argument alone, written by its position or by its parameter's name, with
  the reason "the expression is passed where the text of the argument is kept", and fixes the rest of the file. An
  argument that sets a property or a field of the attribute is fixed.
- **The texts about the rules of `.editorconfig`, the strictness and the structure say what a review does with
  them.** A review judges the rules of `commitfence.json`.
  - `rules show` and `rules list` give the state of a rule of `.editorconfig` as the file sets it: on, off, off
    under the current strictness, or set for some files.
  - `settings show` and the app's Settings say how the severity words of `.editorconfig` mark its rules, as in
    "With Standard, the words of the file mark 1 rule as block, 0 rules as warn and 0 rules as off."
  - `structure set allow` confirms what it did ("Allowed web to use core."). `structure show` and the Architecture
    screen say the directions are not judged by a review.
  - The README describes the same.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.15 — 2026-12-03

### A whole review judges every file it counts

- **`commitfence review --all` judges a tracked file the reading of the whole folder does not take in,** for
  example a `.cs` file under a folder named `bin` or `obj`. In 1.0.0.14 such a file was counted as reviewed and its
  findings were never reported, so `review --all tools` of a folder that held only `tools/bin/Gen.cs` passed. Now
  the analysis says which files it read, and every other listed file is judged on its own, as `review --files`
  judges it. The review says so in a note.

### Fixes

- **A fix leaves an expression alone when the called method receives its text.** A method can take the text of
  one of its arguments through `[CallerArgumentExpression]`, as `Debug.Assert` does for its message. A fix that
  rewrites that argument (`this.` taken away, the other name of a type, the type of `new()`, `.HasValue`, the name
  of a loop counter) leaves such a place alone and says why; every other place of the file is fixed. The text is
  kept only when this call lets the method receive it: `Debug.Assert(this.count > 0, "no items")` gives its own
  message, so `this.` is taken away there.
- A fix of one file cannot resolve what the project's other files and its packages declare. A method declared
  there that receives the text of an argument is not known, and the place is fixed.
- **"Apply fix" in the app marks a finding fixed only when the fix was made from the copy of the file the review
  read.** When the copy on disk is another one (lines written above a finding after a staged review, for example),
  no fix is offered and the finding says which copy differs: "Your copy on disk is not the staged copy this review
  read. Stage it and review again to prepare a fix for this finding." In 1.0.0.14 such a fix could mark a finding
  fixed that it had not fixed.
- A place a fix could not try on its own, because too many places of the file could not be fixed, says so: "the
  fix stopped before trying this place on its own: too many places of the file could not be fixed".
- A loop counter passed to a parameter whose text the method does not keep is renamed.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.14 — 2026-12-03

### A fix is written from the rule

- **`commitfence fix <rule> <file>` and "Apply fix" in the app fix code from the rule itself:** what the rule is
  `for`, its `where`, and what it requires or forbids. It works for a rule you wrote as it does for a shared one.
  `commitfence fix` prints the patch for every place of the rule in the file; with `--apply` it changes that one
  file in place and nothing else.
- **What a fix can write:** blank lines and braces; the body of an `else`; line endings; one variable per
  declaration; the place of attributes and of a documentation comment; the access modifier of a class, a method, a
  constructor, a field and a property; `partial`, `override` and the other modifiers of a declaration; a
  documentation comment with an empty summary, and what an existing comment lacks; `this.` taken away; the other
  name of a type, as `int` for `Int32`; the type of `new()`; `.HasValue` for a comparison with null; the name of a
  loop counter.
- **Every fixed file is proven before it is shown.** The fixed text has to parse, keep every comment and every
  attribute a person wrote, hold the tokens it held apart from the change, and mean the same: a name still binds
  to what it bound to. A place whose proof fails is left alone with its reason, and the rest of the file is fixed.
- **Everything a fix does not have to change stays as it is,** byte for byte: the byte order mark, the line
  endings, tabs and white space.
- **A fix writes nothing C# refuses,** for example `virtual` on a private member or an access modifier on an
  explicit interface implementation. Such a place is left alone and the reason says why.
- **A fix that changes what the program does says so in a sentence,** for example a class that becomes `sealed`.
- **A place that is not fixed gives its reason in plain words.** `commitfence fix` prints one line per place,
  `<file>(<line>,<column>): not fixed: <reason>`. In the app such a finding offers no "Apply fix" and shows the
  reason.
- A rule that has no automatic fix answers "No automatic fix for this rule."
- `commitfence fix` ends with exit code 3 when the settings file is missing or cannot be read, as every other
  command does.

### Two new properties for a rule

- **`isExplicitInterfaceImplementation`, of a method and of a property (an indexer included):** true when the
  member is written with the name of its interface before its own, as `void IDisposable.Dispose()`. C# allows no
  access modifier there.
- **`isFileLocal`, of a class:** true when the class is written with `file`, as `file class Helper`. C# allows no
  access modifier there either.
- A settings file with a rule that names one of them asks for `"requires": "1.0.0.14"`.
- **The shared rules "a method writes its access modifier" and "a class writes its access modifier" leave both
  out,** so an explicit interface implementation and a `file` class are no longer reported. The shared rules file,
  `team/commitfence.json`, asks for 1.0.0.14.

### Linked folders

- **A file behind a symbolic link or a junction that leads outside the folder under review is never opened.** A
  review lists it as `incomplete: not judged: it lies behind the link <link>, which leads outside the folder under
  review` and ends incomplete. `commitfence fix` and `commitfence rules try` refuse it and say why; `fix --apply`
  writes nothing there.
- **A file reached through a link that ends inside the folder under review is judged once, under its own path.**
  The review says so in a note, and a rule's `paths` are matched against that path. A file staged only under the
  link, or staged with other content than under its own path, is judged as its own entry.
- **`commitfence fix`, `rules try`, `review --files` and `review --all .` work from a folder reached through a
  link,** and name each file by its path in the repository.
- `commitfence review --all <folder>` of a link that leads outside the repository ends with exit code 3 and says
  that the folder leads outside.
- A review of a folder does not go into a linked folder, and does not read a file that is itself a link.

### Smaller changes

- A review of a subfolder judges a class's folder inside its project.
- A rule on a complete documentation comment asks for `<returns>` only when the method returns a value.

### Known in this version

- A fix that rewrites an expression (`this.` taken away, the other name of a type, the type of `new()`, `.HasValue`)
  does not look at whether that expression is an argument whose text the called method receives through
  `[CallerArgumentExpression]`. After `this.` is taken away in `Debug.Assert(this.count > 0)`, the message of a
  failed assertion reads `count > 0`. Only the renaming of a loop counter leaves such a place alone.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.13 — 2026-11-30

### CommitFence starts no build

- **No build and no formatter is started.** The only programs CommitFence starts are git, and `dotnet --version` and
  `dotnet --list-sdks` to find the installed .NET SDK. One analysis library reads the code, in reviews and when a
  rule is tried.
- **No copy of a repository is kept.** The data folder holds the history of reviews and nothing of a repository.
- **The downloads have no `analyzers` folder**, and the install scripts no longer look for one.
- **A review ends with its findings and its verdict.** The lines that listed what a review did not check are gone.
  A review of named files that finds nothing ends as passed.
- **`commitfence doctor` has five checks:** the hook, the program git finds, no other copy on the `PATH`, the .NET
  SDK, and `.editorconfig`.
- **`commitfence fix` and "Apply fix" answer "No automatic fix." for every finding** in this version.

### Trying a rule

- **`commitfence rules try` and the Try it panel judge the sample with the same analysis as a review.**
- A rule that cannot be tried on a sample says "cannot be tried on sample code" and why.
- A piece of code the sample does not explain, such as a `switch` over an enum the sample does not declare, is shown
  as not covered: "`governingKind` is not known, this code alone does not tell it".
- A `.cs` file given to `commitfence rules try <rule> <file>` is read as a file, so it has to parse as one. Pasted
  code may still be statements or one member on their own.

### A class's folder inside its project

- **New property of a class, `folderInProject`:** the path from the folder that holds the project file to the folder
  of the class's file, with forward slashes and starting with `/` (`/JsonContexts`; `/` beside the project file). A
  settings file with a rule that names it asks for `"requires": "1.0.0.13"`.
- **The team rule "a JsonSerializerContext lives in the JsonContexts folder" now requires `folderInProject` to be
  `/JsonContexts`:** the `JsonContexts` folder of the class's own project. The shared rules file,
  `team/commitfence.json`, asks for 1.0.0.13.
- `folder` is described as what it is: the full folder of the file on disk. To match a folder wherever the
  repository is, write the end of the path, for example `*/Services`.
- CommitFence looks for a project file only inside the folder under review, or between a file and the top of its
  repository, never above.
- `folderInProject` has no value, and a rule that names it is not judged, in two cases: `commitfence review --all`
  of a subfolder whose project file is above that subfolder, and a file that is judged as git holds it because the
  working folder holds another version.

### Smaller changes

- The README says the .NET SDK must be installed on the machine, and its steps for a build server no longer restore
  packages.
- The catalog describes a usage and a compiler warning as they are now.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.12 — 2026-11-30

### No review builds the code any more

- **Every review reads the files and judges them with the new analysis library.** The hook before a commit, the hook
  before a push, `commitfence review --push`, `--base` and `--head`, `--staged`, `--files`, `--all` and the three
  choices of the app's Review screen no longer run `dotnet build`, no longer check out a copy of the repository and
  take no lock. Git says which files and which lines a commit or a push changes; the files are read where they are.
- **How long it takes**, measured on Windows from the start of the program to its end: the hook before a commit about
  1.2 seconds for a commit of three files; a push of the same three files 1.7 to 2 seconds; the whole of CommitFence's
  own source, 1,651 files, 8 to 10 seconds with `review --all .`, where it took about a minute and left a copy of the
  repository behind.
- **The rules about what the code means are judged in every review**, the hook before a commit included: for example
  "no System.Tuple", "switch only on enums and integers", "slice text with ReadOnlySpan<char>, not string.Substring,
  Split or IndexOf" and "a static get-only property instead of const, unless the language needs a constant". They used
  to need a build.
- **A name that cannot be resolved gives no answer, never a guess.** The library reads the files of the folder or the
  one file it is given, and the reference assemblies of the installed .NET SDK. A name that comes from a NuGet
  package, from code a source generator writes or from another folder is not known to it: the rule is not judged on
  that piece of code and nothing is reported for it.
- **The .NET SDK must still be installed.** The library reads its reference assemblies. Without an SDK no C# rule is
  judged, and the review says so and ends incomplete.

### What a review no longer reports

Each review names these in one line, "This review made no build: it left out ...", and they are never counted as
passed:

- the diagnostics of `.editorconfig` rules,
- the compiler's errors and warnings: a push of code that does not compile is no longer stopped,
- the rules that read a project's build settings,
- the structure rules: the directions between layers are not judged in this version. `commitfence structure show`
  and the Architecture screen keep their diagram and editing, and show a judgment only if an earlier version saved
  one.

`commitfence fix` and the fix of the app act on `.editorconfig` findings only, so they find nothing to fix in this
version.

### What is judged is what is committed or pushed

- **A file changed on disk after it was staged or committed is judged as git holds it.** The hook before a commit
  used to judge the file on disk. Now a breach that is staged and then fixed on disk without `git add` still stops the
  commit, and a file staged clean and broken on disk afterwards passes. The same holds for a push and for a range of
  commits, and for a pushed branch that is not the one checked out. The review says "1 file was judged as git holds
  it, because the working folder holds another version; the rules that read a file's name or folder were not judged
  for it."
- **`commitfence.json` and the shared rules file are read from the working folder in every review**, a push
  included. A message about that file says "commitfence.json (in the working folder)".

### A whole folder

- **`commitfence review --all` reads the working folder.** Git still lists the files; their content is what is on
  disk, changes that are not committed included. The review is headed "the whole of <folder>, as it is in the working
  folder", and says so when the folder holds a file git does not track, which takes no part in the findings.
- The files of a folder are judged together, so a name one file declares resolves in another: a `switch` over an enum
  of another file is not reported, and a `const` field that another file needs as a constant is not reported.
- When one file does not parse, the others are judged one at a time and the review says so.
- `--quick` is accepted with `--all` and with `--staged`, and changes nothing: no review builds.

### Smaller changes

- A line that starts with `#if` inside a string or a comment no longer makes a review incomplete.
- A review of named files judges the rules about what the code means, and no longer ends with the advice to run a
  build.
- Trying a rule on sample code, `commitfence rules try` and the Try it panel, judges the rules about what the code
  means with no build: 12 of 73 rules still cannot be tried on sample code, where 29 could not.
- The rules catalog and the condition editor say "Not known from the file alone" where they said "Needs the build".
- The SARIF report no longer carries the property `commitfence/leavesOutUncommittedWork`.
- The code that built and evaluated C# projects is removed from the program, about 14,700 lines with its tests. What
  an earlier version left in the data folder for a repository that is gone is still removed as before.

### Known in this version

- On a checkout that holds its files with CRLF line endings while git holds them with LF (`core.autocrlf` on), a rule on
  line endings reads the file on disk and reports it, in the hook before a commit as in 1.0.0.11 and now also in a review
  of a push. A repository whose `.gitattributes` keeps every file LF on disk is not affected.
- A rule on a class's `folder` reads the file's full directory on disk, not a path that starts at the top of the
  repository: write the folder so that it matches the end of the path, for example `*/JsonContexts`.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.11 — 2026-11-30

### The hook before a commit

- **It reads the files where they are.** A review without a build (`commitfence review --hook pre-commit`, which is
  the line `commitfence init --hook pre-commit` installs, and `review --staged --quick`) reads the files of the commit
  in the working folder. It no longer checks out a copy of the repository, takes no lock, and leaves nothing in
  CommitFence's data folder. On a small repository it takes about half a second.
- Git still says which files and which lines the commit changes; their content, and `commitfence.json`, are read from
  disk. A file that is staged and then edited without `git add` is reviewed as it is on disk.

### Reviews that build

- **A build that fails says so once.** When a project does not build, the rules that need the compiler cannot run.
  The review now gives every one of them the same reason, "the build fails, so nothing is known about what the code
  refers to. Fix the build first", with the project and the number of errors, and ends its summary with that advice
  and the number of rules it concerns. The errors are counted in plain words ("1 compile error", "2 errors of rules
  set to error").
- **The plain report is shorter.** Rules that were not run for the same reason are one line that names them all,
  instead of one line each.
- **The data folder stops growing.** What a review keeps of a tree it has built is compressed (19 times smaller on
  CommitFence's own source) and limited to about 100 MB for each repository, the two newest always kept. The files
  earlier versions kept are removed at the first review that builds.

### Documentation

- The README's install step for a build server names no particular version.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.10 — 2026-11-29

### The team's rules (`team/commitfence.json` and `CONTRIBUTING.md`)

- **Partial methods:** the example rule file no longer asks an access modifier of a partial method declared without
  a body (`partial void OnNameChanged();`). C# allows that form only without a modifier, so the check asked for
  something the code could not do. The file has 69 checks.
- `CONTRIBUTING.md` says what three of its rules mean where they were read in two ways: the explicit-modifier rule
  exempts that form of partial method; "one authored type per file" does not apply to a type declared inside another
  type; and a frozen collection is a class-level `readonly` field or get-only property, never a collection that a
  method builds, uses and throws away.

### Inside

- CommitFence's own source follows those readings: seven collections that lived for one call are plain again, and
  five lookups that a class keeps and never changes are frozen. Nothing a user sees changes.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.9 — 2026-11-29

### Build servers

- **Install scripts:** `scripts/install-commitfence.sh` (Linux and macOS) and `scripts/install-commitfence.ps1`
  (Windows, PowerShell 7) put the command line on a build runner in one step. Each downloads the latest release, or
  the version it is given, verifies the signature of `SHA256SUMS.txt` with the public key written in the script,
  checks the archive against the list and only then installs. A wrong signature, a missing checksum line or a
  changed archive stops the script before anything is installed.
- The README's build-server passage is four ordered steps (install, `dotnet restore`, review with a SARIF log,
  upload) with one complete GitHub Actions job.

### Rules

- **Partial methods:** a method has two new properties a rule can ask about, `isPartial` and `hasBody`. A rule
  "every method writes its access modifier" can now leave alone the part of a partial method where the compiler
  forbids one. A rule that uses either asks for CommitFence 1.0.0.9.
- **A complete example of a team's rules:** `team/commitfence.json` holds 70 checks for the C# conventions this
  repository is written to (`CONTRIBUTING.md`), and the repository's own `commitfence.json` shares them with
  `"extends"`. CommitFence's whole source follows them, and every build reviews the whole tree against them.

### The app

- An error nobody expected no longer closes the window without a word: the app says so and writes the error to
  `crash.log` in its data folder (the newest 50 entries).
- The folder button's tooltip shows the folder that was just picked.

### Fixes

- **The first review of a repository on a machine** read a property that a package sets (`IsTestProject` from
  `Microsoft.NET.Test.Sdk`, for example) as empty, so a rule about a project could report it wrongly once and not
  again. The project is now read again after its packages are restored.
- A package asked for with a floating version (`1.*`) is restored without the network.
- A package that is only in a fallback folder the repository's `NuGet.config` names is found by a review.
- A line that uses a tuple gets one finding of a rule on tuple types, not several.
- Two reviews at the same moment can no longer read a half-written file of the toolchain.
- A program started without a list of environment variables runs instead of failing.
- Merging the same finding from many projects takes linear time again.
- The private copy of a repository that no longer exists is removed, once a day.

### Known limits

- On the first review of a tree, a source file or a compilation symbol that a package adds to a project is not yet
  seen as part of that project; the next review sees it.
- One project that cannot be built leaves every rule that needs the build "not run" for the whole review.
- A project whose packages really are missing from the machine is restored twice before the review says so.
- Answers and evidence kept in the data folder for old commits are not removed while their repository exists.
- The PowerShell install script needs PowerShell 7; Windows PowerShell 5.1 does not run it.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.8 — 2026-11-28

### One rule file for many repositories

- **`"extends"`:** a repository's `commitfence.json` can share rules from other files, by a path relative to its
  folder or an absolute one (a sibling folder or a git submodule both work). The shared rules apply first, in order,
  then the repository's own. A repository rule with the same `id` replaces a shared rule whole, and
  `{ "id": "X", "enabled": false }` switches one off.
- `commitfence rules disable <id>` and `rules enable <id>` write and remove that entry. Editing or removing a shared
  rule from the repository is refused and names the shared file; `rules copy` to a new `id` makes a repository rule.
  `rules list` marks each shared rule with its file.
- A review names the shared files it read in its first lines. A missing or unreadable shared file fails the review
  with its path (exit code 3). A file with `extends` asks for CommitFence 1.0.0.8.

### Rules: many more things a rule can be about (C#)

- **Constructs:** forbidden syntax, one kind per rule: `?.`, `??`, patterns, lambdas, local functions, `new()`,
  collection expressions, primary constructors, `using var`, tuples, `#nullable`, `!`, `this.` (allowed where C#
  needs it for an extension method), attributes on the same line, `== null` on a nullable value, and more.
- **Statements:** blank lines between steps: after an early return, between a declaration and its guard, before the
  first action, before a test's assertions; and what a statement follows.
- **Loops, fields, properties, constructors and switch statements**, each with what it can be checked for (a loop's
  counter and depth, a field's access and whether the language needs it to be `const`, a property's setter and
  documentation, a switch's type).
- **Compiler warnings from the build:** a team can make `CS0162`, `CS0168` or `CS0219` block. Such a rule replaces
  exactly the warning it was made from.
- **Projects and solutions**, with their MSBuild-evaluated settings: target frameworks, package versions (central
  package management included), WPF, Windows Forms and MAUI.
- **New properties:** a file's line endings, line count and whether its types match its name; a class's folder and
  base types; whether a method's or constructor's documentation is complete (summary, every `param` and
  `typeparam`, `returns`); how a usage is written and called, its type arguments and the parameter types passed.
- `commitfence catalog csharp` lists every kind and property, the JSON Schema knows them all, and the rule page has
  a Try it example for each new kind but compiler warnings. A rule that uses them asks for CommitFence 1.0.0.8.

### Fixes

- Members of a C# 14 `extension(...)` block belong to the class around the block.
- A documentation comment above an attribute counts as the member's documentation.
- A push that changes only a solution file needs no `commitfence.json`.
- A file's line count ends lines where the compiler does, Unicode line separators included.
- CommitFence's own code passes `dotnet format --verify-no-changes`, checked on every build.

### Known limits

- Whether a `const` is needed is seen inside its own project only: a public `const` another project needs must be
  exempted.
- Complete documentation reads the written return type: a `using` alias that renames `Task` can fool the `returns`
  check.
- Changing the line above a statement, the declarations above it or an earlier assertion reviews that statement
  again, so an old missing blank line there is reported then.
- A switch whose type differs between two builds of one file is judged once per kind.
- The copied setup commands use `&&`: they run in PowerShell 7 and in git's own shells, not in Windows PowerShell 5.1.
- lefthook does not escape the hook's arguments: a remote name or URL holding `"`, `$` or a backtick is read by the shell.
- A copied Windows command whose hook path holds an apostrophe does not run as copied.
- The GitHub code scanning upload has not been tried on a hosted runner yet.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.7 — 2026-11-27

### Build servers and editors

- **A SARIF report:** `commitfence review ... --format sarif` prints the findings as a SARIF 2.1.0 log for build servers
  and GitHub code scanning; `--output <file>` writes the report to a file and keeps the plain text on the console. The
  log names the reviewed commit and the remote, names files by their repository paths, shows no path of the machine,
  keeps findings set aside as accepted suppressions, and says when the review could not cover everything. A report
  that cannot be written fails a review that would have passed (exit code 3). The README shows a GitHub Actions job.
- **A JSON Schema for `commitfence.json`**, at `https://commitfence.com/schema/commitfence.schema.json`: an editor
  completes and checks the keys, the things a rule can be about and each one's properties. The file may name it with
  a `"$schema"` key, kept first when the file is saved; such a file asks for CommitFence 1.0.0.7.

### The app

- **Settings sets your own strictness:** "Your own" chooses what `error`, `warning` and `suggestion` do to a push, each
  in its column, saved at once; going back to a preset can be undone, and a refused save can be tried again.
- **Rules:**
  - A new rule's ID is chosen before saving. A refused ID is said once, beside the field, with a way out
    ("Use TEAM006"). A rule of the same ID in the list is marked.
  - A new rule is first in the list, marked "Not saved yet", until it is saved.
  - A rule of `.editorconfig` set in several places lists every place on its own line, with its effect and a link to
    its line. When the places differ, its effect reads "Varies" and the row looks the same under every filter. Under
    a filter, the places that do not match are dimmed.
  - A rule of `.editorconfig` is listed under every effect it has.
  - "Save rule", while a rule cannot be saved, says why and takes you to what is in the way.
  - Every tooltip in the app is dark.
- **Review lists every file a review covered,** one row each, long paths cut at folder boundaries. The files without
  findings open in a list you can filter. A review with no findings shows its files in the Files panel.
- `commitfence stats` says where reviews came from: the hook, the command line or the app's Review.

### Fixes

- A review no longer stops when the address of the remote cannot be read.
- Applying a fix is no longer recorded as a review.
- A finding with no file is no longer counted or listed as a file; a rule chosen in a folder review keeps every file
  listed.
- Review no longer shows an empty card under the files when every clean file is already listed.
- Changing the structure of a file that has a `"$schema"` line or newer rule features raises the version it asks for.
- Strictness saves and Undo are protected from changes made to the file meanwhile.
- Rule tooltips stay inside the window and clear of the condition they describe; shortened values keep whole
  characters.
- Setup paths use one kind of separator.

### Known limits

- The copied setup commands use `&&`: they run in PowerShell 7 and in git's own shells, not in Windows PowerShell 5.1.
- lefthook does not escape the hook's arguments: a remote name or URL holding `"`, `$` or a backtick is read by the shell.
- A copied Windows command whose hook path holds an apostrophe does not run as copied.
- The GitHub code scanning upload has not been tried on a hosted runner yet.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.6 — 2026-11-26

### Rules

- **Comparisons:** a condition can be a limit (`atLeast`, `atMost`), a range (both), a value it must not be (`not`), or
  a wildcard pattern (`matches`, with `*` and `?`). A method rule can say
  `"require": { "parameterCount": { "atLeast": 1, "atMost": 5 } }`.
- **New things to look at:** a method's `nestingDepth`; a class's `isNested` and `isNamedLikeFile`; and file rules, `for:
  "file"`, with the file's `name` and `typesInFile`. A file rule applies when the file is added or renamed, or when any
  line in it changes.
- A rule that uses any of these writes `"requires": "1.0.0.6"` into `commitfence.json`. An older CommitFence then says
  the review is incomplete and asks to be updated, instead of misreading the rule.
- **The rule page** sets where a rule applies, what a finding says and why, several requirements, and a comparison that
  fits each property. A rule that cannot be saved says why, in its head and under the part that is wrong. A range reads
  "is between 1 and 5" and cannot be reversed.
- Trying a rule that reads the file's name asks for a file, and shows the command to run with a Copy button.

### Reviews

- **Review the staged changes** in the app, or with `commitfence review --staged`. `--quick` (also with `--files`)
  reviews without a build and leaves out the rules that need one.
- **Open at line:** each finding's code opens its file at the line. When the code on disk moved, is not found or is found
  more than once, the code head says so and the file opens at the top.
- A change loads only the C# projects it can reach, so a change in one product costs what that product alone costs.
- A push is reviewed against the remote git would push to, following `push.default`, and says when git would refuse it.

### Setting a repository up

- **`commitfence init` adds the review line to the `pre-push` hook** of husky, lefthook (its `commands` and its `jobs`
  forms) or a plain git hook, keeping shared and Git LFS hooks intact. `--hook pre-commit` reviews the staged files
  without a build; `--print` shows both changes first.
- **In the app,** Rules can start `commitfence.json` and Doctor can preview the hook line, add it, and give the commands
  that commit only the setup file.

### Fixes

- A review run from a subfolder uses the repository's own settings.
- The branch in the window follows a checkout made outside the app.
- A review that finds no push clears the findings of the review before it.
- A staged or folder review that could not finish says so, even when it also found something.
- The rule of a finding is read from the tree the finding came from.
- A rule that sets two conditions on one property is refused instead of losing one.
- New and Duplicate never propose a rule ID that already exists, also beside a very long one.
- A finding of a rule ID without a description keeps its effect and says so.
- A suppression whose ID is a constant, or cannot be resolved, is kept; Exemptions reads an ID written as joined strings.
- Projects that reference other project types or move their build inputs are reviewed.

### Known limits

- The copied setup commands use `&&`: they run in PowerShell 7 and in git's own shells, not in Windows PowerShell 5.1.
- lefthook does not escape the hook's arguments: a remote name or URL holding `"`, `$` or a backtick is read by the shell.
- A copied Windows command whose hook path holds an apostrophe does not run as copied.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.5 — 2026-11-26

### Apply fix

- **A finding of a rule of `.editorconfig` can be fixed from Review.** When the finding is opened, CommitFence prepares
  the fix with the SDK's own formatter and shows the whole change: how many places, the lines added and removed, which
  place is this finding and which another, and that the formatter fixes every occurrence of the rule in the file, also
  on lines the push did not change. "Apply fix" writes exactly what is shown, only while the file is still the one that
  was reviewed; otherwise it writes nothing and says why.
- After a fix, every finding it covers is marked Fixed, the file counts what is still open, and a line under the verdict
  says that the fix is not committed yet: review again to update the verdict.
- **`commitfence fix <rule> <file>`** shows the same change on the command line, and `--apply` writes it. It takes the
  same choice of changes as `review` (`--staged`, `--base` / `--head`, `--all`).
- A fix keeps the file's line endings and byte order mark; when the formatter changes them on purpose, the change says
  so in words.
- Team rules, structure rules and compiler errors have no automatic fix: they keep "Copy as a prompt".

### Review

- A warning's marked line is drawn in the warning's colour, not the colour of a blocking finding.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.4 — 2026-11-25

### Reviews

- **A push of several branches is reviewed in full even when git is slow.** When git ran out of time preparing one
  branch, it left a lock behind and the next branch was not reviewed at all, so its findings were missing. Now the
  branch that ran out of time is reported as incomplete, with the reason, and the next one is reviewed.

### The app

- **One theme, dark**, whatever the system's theme.
- **Dashboard:** the headline says how many reviews were blocked or incomplete (an incomplete review also stops a push
  through the hook); the period counts reviews from the hook, the command line and Review alike; a busy day is drawn
  up to the top line with how many more were not drawn, tied to its own day; the chosen day is marked; time per review
  stands under the rules most broken.
- **Exemptions:** repeated exemptions are grouped by rule and by where the rule comes from; a finding opens on its own
  line; each file says how many findings it has; rules the repository does not have get their own heading; "Show all"
  keeps the keyboard in place; one line is counted once.
- **Doctor:** a failed check shows the hook or `global.json` as it is now and after the fix, with every line the fix
  names marked and its first button as the main one; while it checks, each row says whether it is waiting, checking
  or finished; F5 keeps the keyboard where it was.
- **Settings and the update notice:** clearer headings; the download's progress stays beside its words, and "Try
  again" is easy to find.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.3 — 2026-11-25

### Architecture

- **The diagram is drawn again.** The lines of the chosen module run at right angles, each in its own place, and never
  cross; the rows are numbered as the layers they are; a module not linked to the chosen one is a plain button with a
  clear edge, and the chosen one has a blue edge.
- **"Every direction" is a list by layer** in place of the table: one row per module with the modules it may use. A use
  that breaks a direction is a red mark with the word "Breaks", first in its row. Directions are allowed and stopped in
  the module's panel; the list does not edit.
- **Modules that may use each other** are drawn with their lines, and the list says that they share a layer.
- The panel's remove buttons and "Used by" rows are larger targets, and under "Allow this direction" a line says what
  it writes to `commitfence.json`.

### Dashboard

- **The chart's axis stands on round numbers** (0, 5, 10, and round steps above that).
- **A rule that found things and is off now** keeps its bar in "Most broken", in a neutral colour with the word "Off".
- When the history of reviews could not be read, the notice says that the numbers may leave reviews out and offers
  "Read again". On a day with more reviews than fit as boxes, the chart says why it draws blocks.

### Settings and Doctor

- **Settings shows an update once:** while Settings is open the update notice at the foot of the page steps back,
  since the status row there has the same words and buttons.
- **Doctor**, while it checks again, says "Last checked" with the time of the results it still shows.
- The heading of an empty screen is the size of the screen's name.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.2 — 2026-11-24

### Fixed

- **A review is complete again when a package adds a source file of its own to a project.** With 1.0.0.1 a push that
  touched a test project on xUnit v3 ended as "review incomplete" and was refused, because xUnit v3 compiles one file
  from the package folder. What the build says about a file outside the repository is now left out.

### The five screens, and their commands

- **Dashboard** and **`commitfence stats`:** the reviews of pushes on this machine in the last 30 days, one box per
  review by day (refused, incomplete, allowed), the rules that found the most, the rules that never fired, and how long
  a push waited. The history is kept on your machine, one line per review; a review never waits on it or fails for it.
- **Exemptions** and **`commitfence exemptions list`:** every line of the last commit that sets a rule aside, by file
  and by rule, with the reason it gives. "Narrow the rule" opens the rule on Rules with a new condition.
- **Architecture** and **`commitfence structure show`**, **`structure set`:** the modules in layers, each above the ones
  it may use, with the chosen module's lines drawn and every direction as a table; add, rename and remove modules and
  their parts, allow a direction or stop allowing one, each saved at once and undoable. It says whether the last review
  found a use that breaks a direction, and which.
- **Settings** and **`commitfence settings show`**, **`settings set strictness`:** the strictness of the repository, the
  languages this version reviews, the version with its update status, and the notes of the release.
- **Doctor** and **`commitfence doctor`:** seven checks of whether a push from this machine will be reviewed (the hook
  line first and able to stop a push, the program git finds, the PATH, the .NET SDK, the meaning component, the private
  copy, `.editorconfig`), each with what was found and, when it fails, how to fix it. It changes nothing on your machine.
- **Ctrl+1 to Ctrl+7** open the seven screens; F5 does each screen's "again".

### Rules and reviews

- **Exemptions in the code.** `// commitfence:allow TEAM010: the reason` on the line, or alone on the line above, sets a
  finding of that rule aside; the review says how many were set aside. A comment without a reason sets nothing aside
  and is a finding of its own (`ALLOW001`, it blocks). A compile error cannot be set aside.
- **Strictness.** `"strictness"` in `commitfence.json` is `quiet`, `standard` or `strict`, or a mapping of your own; it
  says what the words `error`, `warning` and `suggestion` of `.editorconfig` do to a push. Standard is what CommitFence
  did before, and is what holds when the key is not there. Team rules keep the effect they were given.
- **A use that breaks a direction** is followed through a renamed file, and is a new one when the file moved to
  another module.

### The app

- **The update notice** is the last row of the page on every screen, with a progress bar and the state of an update
  from "available" to "installed"; the release notes moved to Settings, where "What's new" leads.
- A file rule's page and the new screens wrap long lines of a file in place of cutting them.

### Not in this version

- Architecture does not show or edit reference rules and layout rules: CommitFence reads them and does not judge them
  yet.
- Doctor does not move the hook line for you: it shows the line, says where it belongs and copies it.
- With a strictness mapping of your own in `commitfence.json`, Settings shows it and cannot switch to a preset: remove
  the mapping in the file first.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.1 — 2026-11-24

### Changes

- **A review no longer compiles again a project that did not change.** It uses what that project's last compile found,
  and only while the compiler would be given exactly the same things: the same sources, references, analyzers, settings
  and SDK. A project that owns a changed file is always compiled, and anything that cannot be proven the same is
  compiled again.
- **Copy as a prompt.** A finding, or a whole review, is copied as a prompt to hand to an AI coding agent: two buttons
  on the Review screen, and **`commitfence review --format prompt`** on the command line. The prompt names each rule in
  the words the app uses, says whether it blocks a push or only warns, and does not claim all is well when the review
  could not check everything.
- **A review with thousands of findings opens and scrolls at once.** The Review screen makes only the rows in view.
- **A rule of `.editorconfig` that later sections set differently for some files is shown truly:** what holds for all
  C# files, and each exception with its files and its line. In the app that is in the Rules list, on the rule's page and
  on a finding, which shows the effect that holds for its own file and opens `.editorconfig` at the line that set it; on
  the command line, in `rules list` and `rules show`.
- **A finding from the build whose file cannot be placed makes the review incomplete**, where it could be lost before.
  A repository that sits behind a symbolic link is reviewed by its real path.
- **Updates in the app:** after an install succeeds the app shows the files as replaced, and a late progress report no
  longer changes the status once the install has ended.
- **For those who build it:** the tests are xUnit under `Tests`, run by `dotnet test`; the check scripts are gone.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |

---

## 1.0.0.0 — 2026-11-24

The first release. CommitFence reviews the C# code of a push before it leaves your machine and refuses the push when it
breaks a rule your team has written.

### The command line

- **`commitfence install`** sets the program up for your user, and **`commitfence init`** starts a repository's
  `commitfence.json` and prints the one line to add to its `pre-push` hook.
- **`commitfence review`** judges what a push would send (`--push`), what is staged (`--staged`), a range of commits
  (`--base`, `--head`), named files (`--files`) or the whole of a folder (`--all`).
- A review builds the changed projects in a private copy with the team's own compiler, so rules that need meaning, such
  as what a type really is or what a call refers to, are judged on facts and not on guesses. Only what the push touches is
  judged: an old breach in code the push leaves alone is let go.
- It ends with 0 when the push may go, 1 when a rule that blocks is broken, 2 when the review could not be completed and
  3 for wrong settings or a wrong command. It never says 0 for a review it could not finish.

### The app

- **Rules** lists the team's rules and the rules `.editorconfig` sets, shows each as a sentence, and lets you write,
  copy, switch, remove and undo rules without touching the JSON.
- **Try it** runs a rule on code you type or paste, as you type, and says for each place whether it breaks the rule,
  follows it or is not covered.
- **Review** shows what the push would send: the verdict, the findings by file with the code around each, the count by
  rule, and a review of a whole folder. Light and dark themes follow the system.

### Rules

- A rule says what it is for (an artifact, such as an if statement, a method or a use of an API), where it applies, and
  what the code must or must not be. It blocks the push or only warns.
- Rules live in `commitfence.json` at the top of the repository, with the paths each applies to, a message and a reason.
- The rules of `.editorconfig` (the `dotnet_diagnostic` severities) are read too, and shown as blocking or warning.
- Structure rules say which parts of the code may use which, and a push that makes that worse is refused.
- A repository can require a newest-enough CommitFence with the `requires` key.

### Updates

- Both programs update themselves from the releases on GitHub. The app says when a new release is out, shows its notes
  and installs it on "Update now"; **`commitfence update`** does the same at a terminal, and `--check` only looks.
- An update is installed only when the release's signed list of checksums matches the download, and a failed update
  leaves the installation as it was. A hook run and a build server never check.

### Downloads

| Download | What |
|---|---|
| `CommitFence-win-x64.zip`, `CommitFence-win-arm64.zip` | The app for Windows, with the command line beside it |
| `CommitFence-osx-arm64.zip`, `CommitFence-osx-x64.zip` | The app for macOS (Apple silicon, Intel) |
| `CommitFence-linux-x64.tar.gz` | The app for Linux |
| `commitfence-cli-*` | The command line, `commitfence`, for the same systems |
