<p align="center">
  <img src="docs/images/logo.png" alt="The CommitFence logo: three pickets in purple, blue and green" width="96">
</p>

<h1 align="center">CommitFence</h1>

<p align="center">
  <a href="https://github.com/TheSharpFactory/CommitFence/actions/workflows/ci.yml"><img src="https://github.com/TheSharpFactory/CommitFence/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI on Windows and Linux"></a>
  <a href="https://github.com/TheSharpFactory/CommitFence/actions/workflows/ci-macos.yml"><img src="https://github.com/TheSharpFactory/CommitFence/actions/workflows/ci-macos.yml/badge.svg?branch=main" alt="CI on macOS"></a>
  <a href="https://github.com/TheSharpFactory/CommitFence/releases/latest"><img src="https://img.shields.io/github/v/release/TheSharpFactory/CommitFence" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/TheSharpFactory/CommitFence" alt="MIT license"></a>
</p>

<p align="center">
  A code reviewer for C# that runs before a push and refuses it when the code breaks a rule your team wrote.<br>
  Free and open source. For Windows, macOS and Linux.<br>
  One of <a href="https://www.thesharpfactory.com">The Sharp Factory</a> products.
</p>

<p align="center">
  <a href="https://github.com/TheSharpFactory/CommitFence/releases/latest"><strong>Download</strong></a> ·
  <a href="https://github.com/TheSharpFactory/CommitFence/issues">Questions and bugs</a>
</p>

CommitFence reads the files a push would send and judges the code with its own analysis library, against the rules in
`commitfence.json`. A rule that blocks stops the push, with the file, the line and the reason. Only what the push
touches is judged, so an old breach in code you did not change never stops you. It comes as a command line, for the
`pre-push` hook, and an app, to write and try rules and to read a review.

## Try it

1. **Download** the [latest release](https://github.com/TheSharpFactory/CommitFence/releases/latest) for your
   system: `CommitFence-win-x64.zip` (or `win-arm64`), `CommitFence-osx-arm64.zip` (or `osx-x64`) or
   `CommitFence-linux-x64.tar.gz` holds the app with the command line beside it; the `commitfence-cli-*` downloads hold
   the command line alone. Extract the download into its own writable folder. The app includes its own .NET runtime.
   The command line, also the one beside the app, needs the .NET 11 runtime on your machine, and Git and the .NET SDK's
   reference assemblies to review C# changes. The .NET 11 SDK includes both the runtime and the assemblies
   ([what the command line needs](#what-the-command-line-needs)).
2. **Install the command line** for your user: run `commitfence install`. It records where the program is and puts its
   folder on your `PATH`.
3. **Set a repository up:** in the repository, run `commitfence init`. It writes a `commitfence.json` with no rules and
   adds the review as the first command of a supported `pre-push` hook. For an unrecognised hook, it prints the path and
   the line to add. Use `--hook pre-commit` for a review of the staged files, or `--print` to preview both writes.
   In the app, Rules can start the settings file and Doctor can preview and add the line to a supported existing hook.

   ```
   p="$(git config --get commitfence.path)"; [ -n "$p" ] && [ -f "$p" ] || { echo "CommitFence is not set up on this machine: run commitfence install from the folder you unpacked it to." >&2; exit 1; }; "$p" review --hook pre-push "$@" || exit $?
   ```
4. **Add a rule** (below), then push. A push that breaks a rule that blocks is refused and says why.
5. **The app:** start `commitfenceapp.exe` from a terminal in the repository's folder, or give it the folder as its
   argument. It opens on the Rules screen.

You can review without the hook: `commitfence review --push` says what the hook would say for the current branch.

## A quick look

**Rules.** The team's rules and the rules of `.editorconfig`, each as a sentence you can edit. Try it, under the rule,
runs the rule on the code you type or paste and marks each place that breaks it, follows it or is not covered.

![The Rules screen: four team rules and four rules of .editorconfig in a list, and the page of the rule "No braces around a single-line if" with its sentence, its effect and the box to try it](docs/images/rules-screen.png)

**Review.** What the push would send: the verdict, every finding under its file with the code around it, and the files
of the push, of the staged changes before a commit, or of the unstaged changes before `git add`: every file the review
covered, the ones without findings in a list you can filter. "Open at line" opens a finding's file at its line, and says
so when the code on disk has moved.

![The Review screen after a refused push: one finding blocks it and three only warn, with the code of the blocking finding and the files reviewed](docs/images/review-screen.png)

**Dashboard.** The reviews of pushes on this machine in the last 30 days: how many were blocked or incomplete, which
rules found the most, which never fired, and how long a push waited.

![The Dashboard: a chart with one box per review by day, the rules that never fired, and the rules most broken](docs/images/dashboard-screen.png)

**Architecture.** The modules of the repository in layers, each above the ones it may use. Every direction is also a
list by layer, and each change is saved at once.

![The Architecture screen: eleven modules in seven layers with core-review chosen, solid lines to the three modules it may use and dashed lines from the four that use it](docs/images/architecture-screen.png)

**Exemptions, Settings and Doctor.** Every line that sets a rule aside, with its reason; the strictness of the
repository, a preset or your own, the version and its updates; and seven checks of whether a push from this machine will
be reviewed, each with how to fix it.

## The command line

| Command | What it does |
|---|---|
| `commitfence install [--print] [--no-path]` | Sets the program up for your user |
| `commitfence init [--hook pre-push\|pre-commit] [--print]` | Starts `commitfence.json` and adds the line to a supported hook. `--print` previews the changes. |
| `commitfence doctor` | Checks whether pushes from this repository will be reviewed and explains how to fix failed checks |
| `commitfence settings show`, `set strictness <quiet\|standard\|strict>` | Shows or changes how the severity words in `.editorconfig` mark its rules: block, warn or off. `show` also lists the excluded folders |
| `commitfence settings exclude-folder <pattern>`, `include-folder <pattern>` | Saves a folder that every review leaves out, or removes that saved pattern again ([excluded folders](#excluded-folders)) |
| `commitfence stats [--all]` | Shows the push reviews on this machine from the last 30 days, from the hook, the command line and the app's Review: the rules they found and how long they took. Use `--all` to list every rule that never fired |
| `commitfence structure show`, `structure set` | Shows modules and allowed directions, or edits a module, part or direction |
| `commitfence exemptions list [--rule <id>]` | Lists the lines of the last commit that set a rule aside, by file, with the reason each one gives |
| `commitfence catalog [<language> [<artifact type>]]` | Lists what a rule can be about and the properties it can look at |
| `commitfence rules list`, `show <id>` | Lists the rules, or shows one, including the rules `.editorconfig` sets |
| `commitfence rules add`, `set`, `copy`, `remove` | Writes, changes, copies and removes a team rule |
| `commitfence rules enable`, `disable`, `severity <id> block\|warn` | Switches a rule, or chooses whether it blocks or only warns |
| `commitfence rules try <id> [<file>]` | Runs a rule on a file, or on standard input if the rule does not read the file's name |
| `commitfence fix <rule> <file> [--apply]` | Prints the patch that fixes every place of a rule in a file, as the file is now; with `--apply` it changes that one file in place and nothing else |
| `commitfence review --push` | Reviews what a push of the current branch would send |
| `commitfence review --staged [--quick]` | Reviews what is staged: the rules about what the code means are judged from each changed file alone. |
| `commitfence review --unstaged` | Reviews what the working folder changed and `git add` has not staged yet, new files included ([before git add](#before-git-add)) |
| `commitfence review --base <revision> [--head <revision>]` | Reviews a range of commits |
| `commitfence review --files <path>... [--quick]` | Reviews the named files: each file is judged whole for what its code means. |
| `commitfence review --all [<folder or project file>]` | Reviews the whole of a folder as it is in the working folder: the files git lists are judged for what their code means. |
| `commitfence review ... --format prompt` | Prints what was found as a prompt to hand to an AI coding agent, in place of the usual report |
| `commitfence review ... --format sarif` | Prints what was found as a SARIF 2.1.0 log, in place of the usual report, for build servers and code scanning |
| `commitfence review ... --output <file>` | Writes the report of the chosen `--format` to the file and keeps the plain text on the console. If the file cannot be written the reason is printed, and a review that would have passed exits 3 |
| `commitfence update [--check]` | Installs the newest release; `--check` only says whether there is one |
| `commitfence --version`, `--help` | The version and the usage |

`commitfence --help` has every option. Exit codes of `review`: 0 the push may go, 1 a rule that blocks is broken,
2 the review could not be completed, 3 wrong settings, a wrong command, or a review that would have passed whose
report `--output` could not write.

On a build server, four steps in order. The example is a GitHub Actions job for pull requests into `main`:

1. **Check the repository out with its history, and install the .NET 11 SDK.** A review of a range reads the commits of
   the range with git. CommitFence runs on the SDK's .NET 11 runtime and reads its reference assemblies to judge the C#
   code.
2. **Install CommitFence** with the script of this repository. It downloads the release, checks its signed list of
   checksums and the download against it, unpacks the program, starts it once and puts the folder on the
   job's path. Give it a version (`--version <version>`, or `-Version <version>` on Windows) to stay on one release.
3. **Review**, and write the SARIF log.
4. **Upload the log**, even when the review blocks, so the findings show on the pull request's lines; the job still
   fails from the review's exit code.

```yaml
permissions:
  contents: read
  security-events: write
  actions: read
jobs:
  review:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v7
        with:
          fetch-depth: 0
      - uses: actions/setup-dotnet@v6
        with:
          dotnet-version: 11.0.x
      - name: Install CommitFence
        run: |
          curl -fsSL https://raw.githubusercontent.com/TheSharpFactory/CommitFence/main/scripts/install-commitfence.sh -o "$RUNNER_TEMP/install-commitfence.sh"
          sh "$RUNNER_TEMP/install-commitfence.sh"
      - run: commitfence review --base origin/main --head HEAD --format sarif --output commitfence.sarif
      - uses: github/codeql-action/upload-sarif@v3
        if: always()
        with:
          sarif_file: commitfence.sarif
```

File locations in the SARIF log are URIs relative to the repository. Diagnostic text is kept as it was reported and may
contain absolute paths of the machine that ran the review, so consider what you share when you upload the log.

The job needs the history of the branch the pull request targets (`fetch-depth: 0` fetches it) and the permission to
upload. A private repository also needs `actions: read`, and GitHub Code Security for code scanning. On a Windows
runner the install step uses `scripts/install-commitfence.ps1`, which needs PowerShell 7.1 or later (`shell: pwsh`):

```yaml
      - name: Install CommitFence
        shell: pwsh
        run: |
          $script = Join-Path $env:RUNNER_TEMP 'install-commitfence.ps1'
          Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/TheSharpFactory/CommitFence/main/scripts/install-commitfence.ps1' -OutFile $script
          & $script
```

The public key that checks a release is written inside the script. A team that wants the job to depend on nothing but
the release copies the script into its own repository and runs it from there.

Upload the report from the same revision the review read: the one that was checked out, which the report names.

### What the command line needs

There is one command line for each system, and it runs on the .NET you already have for C# development. The app is
different: it carries its own .NET runtime and starts without one. The command line beside the app is the same program as
the `commitfence-cli-*` download, so the hook, a terminal and a build server need .NET 11 even where the app runs
without it.

| To | You need |
|---|---|
| Start `commitfenceapp` | Nothing more |
| Start `commitfence` | The .NET 11 runtime for the same system and processor (the .NET 11 SDK includes it) |
| Review C# code, in either | Git and the .NET SDK (its reference assemblies) |

| System | Command line download | Install script |
|---|---|---|
| Windows x64 | `commitfence-cli-win-x64.zip` | `install-commitfence.ps1` |
| Windows ARM64 | `commitfence-cli-win-arm64.zip` | `install-commitfence.ps1` |
| Linux x64 (glibc) | `commitfence-cli-linux-x64.tar.gz` | `install-commitfence.sh` |
| macOS Intel | `commitfence-cli-osx-x64.tar.gz` | `install-commitfence.sh` |
| macOS Apple silicon | `commitfence-cli-osx-arm64.tar.gz` | `install-commitfence.sh` |

- **.NET in a folder of its own.** The program finds .NET in its usual folder. If yours is somewhere else, set
  `DOTNET_ROOT` to the folder that holds the `dotnet` program, for your user and not only in one terminal: a Git hook
  started by an editor or a Git client needs it too.
- **The install scripts check first.** They verify the signature and the checksum, unpack the new program inside the
  target folder and start it once before they replace anything. If it cannot start, for example because .NET 11 is
  missing, they say why and install nothing, and an earlier install in that folder stays as it was. `--source-dir`
  (`-SourceDir` on Windows) installs from a folder that holds the release files.
- **Coming from a command line that carried its own runtime** (1.0.0.32 or earlier, alone or beside the app): install
  .NET 11 before you update.
- **Coming from the lightweight Linux command line** (1.0.0.32 or earlier): `commitfence update` finds no download for
  it any more. Run `install-commitfence.sh` once with `--dir` and the folder it is in. Later updates work as usual. The
  script no longer has a `--lightweight` option.
- Keep a command line of its own in a separate folder from the app, since a folder that holds both programs updates as
  the app.

## Before git add

Run `commitfence review --unstaged` after editing and before staging. In the desktop app, open **Review**, select
**Unstaged changes**, then press **Review now**. Both use the same review service.

The review compares tracked files on disk with the active Git index. If you staged a change to method B and then
edited method C in the same file, a method-level rule can report C here. Use `review --staged` to check B.
New, non-ignored files and `git add -N` files are reviewed in full, including before the first commit.

For an existing file, a finding about a code element is reported when a changed line touches that element or a span
it depends on. File-wide findings and findings without a known span can report older code in a changed file.
Files with only staged edits, deleted files, and timestamp-only or mode-only changes supply no source to review.
Git also omits ignored untracked files and can hide edits to paths marked `assume-unchanged` or `skip-worktree`.
The review skips embedded repositories and submodules.

**For agents.** Exit `0` means the review passed, including warnings or no changes. Exit `1` means a rule blocked.
Exit `2` means the review could not finish and found no blocker. Exit `3` indicates a command or settings error.
A blocker takes precedence if another file could not be checked. Inspect coverage in the report for both.
Resolve a merge conflict or rerun a review that detected a change during reading. When a Git clean or process filter
makes the line numbers of a modified source unreliable, stage the intended change and use `--staged`, or use
`--all` for a whole-folder review.

Use `--settings`, `--format text|prompt|sarif`, or `--output` with this scope. The review leaves working source
and the Git index alone. Save a report outside the repository if you want to keep it out of the next review.

**Example.** Suppose your settings enable the fixable rule `TEAM010` and the review reports it in `src/Orders.cs`.
The first fix command previews every matching fix in the working file, including matches outside your edit.
Inspect that patch before running the line with `--apply`. Applying it changes the working file and leaves the
index alone. The `git add` below stages the entire named file. Use `git add -p` to select individual edits.

```sh
commitfence review --unstaged
commitfence fix TEAM010 src/Orders.cs
commitfence fix TEAM010 src/Orders.cs --apply
commitfence review --unstaged
git add -- src/Orders.cs
commitfence review --staged
```

## What a rule is

A rule says what it is about, where it applies, and what the code must be. The rule "No braces around a single-line if"
reads: *for an if statement in C#, where it has one statement in its body and the body fits on one line, require that
braces is false.* It blocks the push. Written with the command line:

```
commitfence rules add TEAM010 --for if-statement --title "No braces around a single-line if" --where statementsInBody=1 --where bodyFitsOnOneLine=true --require braces=false
```

The command, or the same rule made on the app's Rules screen, writes it into `commitfence.json` as:

```json
{
    "rules": [
        {
            "id": "TEAM010",
            "language": "csharp",
            "for": "if-statement",
            "severity": "block",
            "title": "No braces around a single-line if",
            "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
            "require": { "braces": false }
        }
    ]
}
```

A condition can also be a comparison: `atLeast`, `atMost` (both make a range), `not`, or `matches` with a wildcard
pattern (`*`, `?`). For example, a method rule can set `"require": { "parameterCount": { "atLeast": 1, "atMost": 5 } }`.
A rule can also be about a whole file (`"for": "file"`, with its `name` and `typesInFile`).

A rule can be about if statements, methods, classes, files, and usages (what a name in the code refers to). It can also be about
constructs (forbidden C# syntax, one kind each: `?.`, `??`, patterns, lambdas, local functions, `new()`, `[1, 2]`,
primary constructors, `using var`, tuples, `#nullable`, `!`, `this.`, attributes on the same line, `== null` on a
nullable value, and more), statements (blank lines between steps: after an early return, before a guard, before the
first action, before a test's assertions), loops, fields, properties, constructors, switch statements, projects
and solutions. Run
`commitfence catalog csharp` for the full list of what a rule can be about and every property it can look at.

A rule can forbid something altogether, apply only to some paths, and carry a message and a reason. Here are two more
rules, made on the Rules screen or with the command line:

```
commitfence rules add TEAM020 --for construct --title "No null-conditional operators" --where kind=conditional-access --forbid
commitfence rules add TEAM021 --for loop --title "Outer zero-based for loops use counter i" --where kind=for --where startsAtZero=true --where forDepth=0 --require counter=i
```

Starting with an empty rule set, the two commands save this `commitfence.json` file.

```json
{
    "rules": [
        {
            "id": "TEAM020",
            "language": "csharp",
            "for": "construct",
            "severity": "block",
            "title": "No null-conditional operators",
            "where": { "kind": "conditional-access" },
            "forbid": true
        },
        {
            "id": "TEAM021",
            "language": "csharp",
            "for": "loop",
            "severity": "block",
            "title": "Outer zero-based for loops use counter i",
            "where": { "kind": "for", "startsAtZero": true, "forDepth": 0 },
            "require": { "counter": "i" }
        }
    ]
}
```

Use the app's Rules screen or the `commitfence rules` commands to change rules. Both check the changes and save
the file. CommitFence reads settings directly and reports any errors. The
[published JSON Schema](https://commitfence.com/schema/commitfence.schema.json) is available for external tools.

## One rule file for many repositories

A repository's `commitfence.json` can share rules from other files with `"extends"`. Each entry is a path relative to
the repository file's folder or an absolute path; a file in a sibling folder or in a git submodule both work. The shared
files' rules apply in order first, followed by the repository's own rules. A repository rule with the same `id` replaces
the shared rule whole at that place, and `{ "id": "X", "enabled": false }` switches a shared rule off.

`commitfence rules disable <id>` writes that entry into the repository's `commitfence.json` (and `enable` removes it).
Editing or removing a shared rule from the repository is refused and names the shared file instead, while
`commitfence rules copy` to a new `id` makes a repository rule. `commitfence rules list` marks each shared rule with its
file, a review names the shared files it read in its first lines, and a missing or unreadable shared file fails the
review with exit code 3.

A shared file (for example `../team/commitfence.json`) holds rules only:

```json
{
    "rules": [
        {
            "id": "TEAM010",
            "language": "csharp",
            "for": "if-statement",
            "severity": "block",
            "title": "No braces around a single-line if",
            "where": { "statementsInBody": 1, "bodyFitsOnOneLine": true },
            "require": { "braces": false }
        }
    ]
}
```

The repository's `commitfence.json` extends it, switches a rule off if needed, and adds its own rules:

```json
{
    "extends": [ "../team/commitfence.json" ],
    "rules": [
        { "id": "TEAM010", "enabled": false },
        {
            "id": "REPO001",
            "language": "csharp",
            "for": "method",
            "severity": "warn",
            "title": "Keep methods at most 40 lines",
            "require": { "lines": { "atMost": 40 } }
        }
    ]
}
```

A `commitfence.json` can also carry an optional `requires` key, such as `"requires": "1.0.0.8"`. A team supplies it to name
the lowest CommitFence version it accepts, and CommitFence never adds or raises it. Saving from the Rules screen, the
`commitfence rules` commands or the `commitfence settings` commands keeps the key as it was, and a file that has no
`requires` gets none. A review reads `requires` from the repository's file and from every shared file it extends, and
applies the highest one. A program older than that says the review is incomplete and asks to be updated.

## Good to know

- **It updates itself.** The app says when a new release is out, shows its notes and installs it on "Update now".
  The command line says so in one line, at most once a day and only at a terminal; `commitfence update` installs it.
  A hook run and a build server never check and never use the network. An update is installed only when the
  release's signed list of checksums matches the download. An update keeps what you installed: the app with its
  command line takes the app download, and a command line of its own takes the command line download. The command
  line needs the [.NET 11 runtime](#what-the-command-line-needs) after an update too.
- **C# only.** Other languages are not reviewed.
- A review reads the files where they lie and judges them against the rules; when it cannot finish, it says so and
  the push is not allowed, and it never passes a review it could not finish.
- **Setting a rule aside.** `// commitfence:allow TEAM010: the reason`, on the line or alone on the line above,
  sets a finding of that rule aside. The reason is required: a comment without one is a finding of its own.
- **Strictness.** Settings in the app, or `commitfence settings set strictness quiet|standard|strict`, writes
  `"strictness"` in `commitfence.json`: how the words of `.editorconfig` mark its rules on Rules. Without it, `error`
  marks a rule as block, and `warning` and `suggestion` as warn. "Your own" on Settings maps the three words to `block`,
  `warn` or `off`, and is saved as, for example, `{ "error": "block", "warning": "block", "suggestion": "off" }`.
- The product never writes `.editorconfig`.

## C# style from .editorconfig

A review checks seven kinds of C# style itself, from settings `.editorconfig` may already hold:

| Finding | Preference | What it reports |
|---|---|---|
| `IDE2000` | `dotnet_style_allow_multiple_blank_lines_experimental` | Several blank lines in a row, when set to `false` |
| `IDE0160`, `IDE0161` | `csharp_style_namespace_declarations` | A namespace not written as `block_scoped` (`IDE0160`) or `file_scoped` (`IDE0161`) asks |
| `IDE0065` | `csharp_using_directive_placement` | A `using` directive on the wrong side of the namespace |
| `IDE0036` | `csharp_preferred_modifier_order` | Modifiers out of the order listed |
| Nine IDs | Eight `csharp_style_expression_bodied_*` settings | A body in braces or behind an arrow, when you ask for the other ([bodies](#bodies-braces-or-an-arrow)) |
| `IDE0007`, `IDE0008` | Three `csharp_style_var_*` settings | A type written where you ask for `var` (`IDE0007`), or `var` where you ask for the type (`IDE0008`) ([variables](#variables-var-or-the-type)) |
| `IDE1006` | `dotnet_naming_rule.*`, with its `dotnet_naming_symbols.*` and `dotnet_naming_style.*` | A name that breaks the naming rule for it ([names](#names-your-naming-rules)) |

```ini
[*.cs]
csharp_style_namespace_declarations = file_scoped:warning
csharp_preferred_modifier_order = public,private,protected,internal,static,readonly,async
dotnet_diagnostic.IDE0036.severity = error
```

- **Only what you set.** A check is off until its preference is written and has a severity. The first of these that is
  set decides: `dotnet_diagnostic.IDE0036.severity` (the check's own ID), `dotnet_analyzer_diagnostic.category-Style.severity`,
  `dotnet_analyzer_diagnostic.severity`, then the word after the value. `none` after the value always turns the check
  off. Strictness then decides whether it blocks or warns.
- **Nested files.** The files from the source file's folder up to the repository's top apply, and the nearest wins, so a
  folder can change a preference or only its severity. `root = true` stops the search.
- **File-scoped namespaces need C# 10.** `IDE0161` is reported only where the project files show C# 10 or newer.
- **Which copy is read.** `--staged` takes the code and the settings that are staged, and `--push` and `--base` those of
  the commit under review. `--unstaged`, `--files` and `--all` take those in the working folder. A review of a change
  reports only what its lines touch.
- **Nothing is changed.** The checks read the code and never run `dotnet format`. They offer no fix.

### Bodies: braces or an arrow

Each setting starts with `csharp_style_expression_bodied_`:

| Setting ends in | Finding | Body of |
|---|---|---|
| `methods` | `IDE0022` | A method |
| `constructors` | `IDE0021` | A constructor |
| `operators` | `IDE0023`, `IDE0024` | A conversion operator (`IDE0023`), any other operator (`IDE0024`) |
| `local_functions` | `IDE0061` | A local function |
| `properties` | `IDE0025` | A property with only a getter |
| `indexers` | `IDE0026` | An indexer with only a getter |
| `accessors` | `IDE0027` | One `get`, `set`, `init`, `add` or `remove` |
| `lambdas` | `IDE0053` | A lambda |

| Value | Asks for | Reports |
|---|---|---|
| `false` | Braces | A body behind an arrow |
| `true` | An arrow | Braces that hold one expression, one `return` with a value or one `throw` |
| `when_on_single_line` | An arrow, if the expression fits on one line | The same, but only when it fits. An arrow over several lines stays |

```ini
[*.cs]
csharp_style_expression_bodied_methods = false:warning
csharp_style_expression_bodied_properties = when_on_single_line:suggestion
csharp_style_expression_bodied_operators = false:warning
dotnet_diagnostic.IDE0023.severity = none
```

- **Severity.** The order above applies. The two kinds of operator share one value, and each ID has its own severity: the
  example checks `operator +` and leaves conversions alone. `IDE0053` also needs `suggestion`, `warning` or `error` after
  the value of `lambdas`; the ID's own line can then change that severity or turn the check off, but cannot turn it on.
- **Property before getter.** Where both settings apply to a lone getter, only the property or indexer is reported. With
  `true` or `when_on_single_line` that includes `{ get => x; }`, which can be shortened to `=> x;`. The setting for
  `properties` or `indexers` still comes first when it ends in `suggestion`, `warning` or `error` but its ID is set to
  `none`: if the property or indexer could change, neither it nor its getter is reported.
- **Language version.** An arrow is asked for only where the project files show a C# that has it: C# 6 for methods,
  operators, properties and indexers, C# 7 for constructors, accessors, local functions and any `throw`. Lambdas need no
  such proof otherwise, and braces never do.
- **When it is not safe to say.** A body with `#if` in it is left alone, and so is a lambda whose other form could change
  its type or the overload called. A lambda passed to an extension method such as `Enumerable.Where` may therefore get no
  `IDE0053` suggestion: a file the review did not read could add another overload. If the code read cannot settle that for
  some lambdas, the review says so once in a note, and still passes or fails on the rest.
- **Changed lines.** A review of a change reports a body when a changed line touches it, from its brace or arrow to its
  end. The members next to it are not reported.

### Names: your naming rules

A naming rule in `.editorconfig` ties a group of declarations to a style. Each of the three has a name of your choice:

```ini
[*.cs]
dotnet_naming_rule.private_fields.severity = error
dotnet_naming_rule.private_fields.symbols = private_fields
dotnet_naming_rule.private_fields.style = underscore_camel
dotnet_naming_symbols.private_fields.applicable_kinds = field
dotnet_naming_symbols.private_fields.applicable_accessibilities = private
dotnet_naming_style.underscore_camel.required_prefix = _
dotnet_naming_style.underscore_camel.capitalization = camel_case

dotnet_naming_rule.members.severity = warning
dotnet_naming_rule.members.symbols = members
dotnet_naming_rule.members.style = pascal
dotnet_naming_symbols.members.applicable_kinds = method, property, event, field
dotnet_naming_style.pascal.capitalization = pascal_case
```

Both rules cover a private field, and only `private_fields` is used for it: `private int Total;` blocks and
`private int _rest;` is fine. `public int count;` warns under `members`. Every finding is an `IDE1006`, and its message
names the rule:

```text
Order.cs(3,17): error IDE1006: The name 'Total' does not follow the naming rule 'private_fields': camel case, prefix '_'.
```

- **One rule for each name.** The order of the lines does not matter. The lower `priority` is used first, and a rule
  without one has 0. At equal priority, a rule wins if it requires all the modifiers of the other rule and more. For
  this comparison, `const` includes `static`. Next, prefer a strict subset of accessibilities, then a strict subset of kinds.
  If the sets are equal or neither contains the other, move on. Rule names in alphabetical order break the final tie.
- **Turned off.** `none` as a rule's own severity turns it off, whatever else is set. It is still the rule used for its
  names, so they are not checked at all: a wider rule does not take over.
- **Severity.** The order above applies, with the rule's `severity` line last. A rule at `silent` reports nothing until
  one of the other lines gives it a severity. Strictness goes by the severity of each rule. A review needs no more than
  the rule's own severity, while `dotnet build` reports a name only when one of the other lines sets one.
- **Nested files.** The files merge line by line, so a folder can change only the severity or the prefix of a rule from
  above. In the app, a finding from the working folder opens the line that gave its severity, in the file that holds it.
- **Only complete rules.** A rule needs its `severity`, `symbols` and `style`, a group with at least one line of its
  own, and a style with a known `capitalization`. A rule that lacks one is not used, and nothing says so. In a group, no
  line for kinds or for accessibilities means all of them, and an empty or unknown value means none. The SDK differs
  twice: it has naming rules of its own for a project without any, and it lets a rule whose group is never described
  cover everything. A review does neither.
- **Names decided elsewhere.** Overrides, `extern` methods and members that implement an interface are not reported, but
  their parameters are. This exemption includes static and partial implementations of interface members, even when the
  SDK reports them. Enum members and constructors are never checked.
- **Interfaces the review did not find.** A review of a change or of `--files` reads each file alone, so it does not
  know an interface or a base class declared in another file. A public method, property or event that breaks its rule
  and might be there for an interface is then left out. `--all` reads the files of a project together and leaves a name
  out only when it cannot find the type, as with one from a package, since packages are not read. Both also leave it out
  when a known interface asks for a member of the same name and shape, but a type in one of the two is not found. So a
  review can miss a bad name. The command line says once, in its summary, that names were left out. The app does not
  show it.
- **Partial types.** The name of a type with parts in several files is reported once in each file. If another file holds
  the part that lists an interface, a review that reads one file alone does not know of it, and can report a member that
  the interface names. `--all` needs both the interface definition and the part that lists it. If that part is in an
  excluded folder, `--all` can flag the member too. A missing part can also change which rule applies if it supplies
  the type's accessibility or a modifier such as `static`.
- **Generated code.** Only `generated_code = true` in `.editorconfig` leaves a file out, for every check of this
  section. A name such as `Order.g.cs`, an `<auto-generated>` comment and `[GeneratedCode]` are not looked at, so such a
  file is checked like any other.
- **Changed lines.** A review of a change reports a name when a changed line holds it. An edit further down in the body
  does not bring up a name that was there before.
- **Namespaces.** If several files declare the same namespace with a name that breaks a rule, CommitFence reports
  it in each file. The .NET SDK reports it once.
- **Suppressions.** CommitFence still checks names under `#pragma warning disable IDE1006` or `[SuppressMessage]`.
  Put `// commitfence:allow IDE1006: the reason` on the line with the name or alone on the line immediately above.
- **Nothing is renamed.** A finding offers no fix, and the rules stay in `.editorconfig`: they do not become team rules.
- **How far it was compared.** The choice between two rules that cover the same name was compared with the .NET 11 SDK,
  in either order. Three or more rules for one name were not.

### Variables: var or the type

Three settings each decide for one kind of variable. `true` asks for `var` and reports a written type as `IDE0007`.
`false` asks for the type and reports `var` as `IDE0008`.

| Setting | Decides for |
|---|---|
| `csharp_style_var_for_built_in_types` | A type C# has a keyword for, such as `int` or `string`, and also `int?` and `int[]` |
| `csharp_style_var_when_type_is_apparent` | A local variable whose value names its type: `new Order()`, `(Order)item`, `item as Order`, `default(Order)`, `Order.Create()` that returns an `Order`, `item.ToOrder()` |
| `csharp_style_var_elsewhere` | Every other variable, such as one that takes the result of another call |

```ini
[*.cs]
csharp_style_var_for_built_in_types = false:warning
csharp_style_var_when_type_is_apparent = true:error
csharp_style_var_elsewhere = true:suggestion
```

```csharp
var count = 3;
Order order = new Order();
Order copy = order.Copy();
```

With these lines at 7 to 9 of `Order.cs`, where `Order` is declared, the review reports:

```text
Order.cs(7,9): warning IDE0008: Use an explicit type instead of var.
Order.cs(8,9): error IDE0007: Use var instead of an explicit type.
Order.cs(9,9): warning IDE0007: Use var instead of an explicit type.
```

- **One setting for each variable.** The table is in order: the first row that fits decides, so `int count = 3;` goes by
  the first setting although its value shows the type. If the setting that decides is off, the variable is not checked:
  the next one does not take over.
- **What is checked.** Local variables with a value, those of `for`, `using` and `foreach`, `out` variables and
  deconstructions. `foreach`, `out` and deconstruction never count as apparent, and `var (a, b)` always goes by
  `elsewhere`. Fields, constants, variables in patterns, several variables in one declaration and variables without a
  value are not checked.
- **Only what you write.** A setting without its line, or without a severity, is off. The .NET SDK takes a missing one
  as `false`, so with a line such as `dotnet_diagnostic.IDE0008.severity = warning` it can report every `var`. A review
  does not.
- **Severity.** A suffix of `:none` always turns that preference off. Otherwise the review checks the shared diagnostic
  ID (`IDE0007` or `IDE0008`), then the Style category, then the global severity. If no override applies, it uses the
  preference's own suffix. A nested file can change one preference independently. In the app, a finding from the
  working folder opens the line that set its severity.
- **Left alone.** A type is not reported when `var` would change it or would not compile, as in `long size = 1;`,
  `IOrder order = new Order();` and `Order order = new();`. An `out` variable is left alone when `var` would call
  another overload, and `var` is left alone when its type has no name to write. A `?` on a class does not count:
  `string? name = Find();` is reported, although `var` does not show the `?`.
- **Types the review did not find.** A review of a change or of `--files` reads each file alone. A variable that rests
  on a type or a method of another file is then left out, and so is `Order order = new Order();` when `Order` is
  declared in another file. The command line says once, in its summary, that variables were left out. The app does not
  show it. `--all` reads the files of a project together and reports them. It still leaves out what rests on code it
  cannot find, such as a package. Even with `--all`, the review can skip an `out` variable in a call to an extension
  method or a method on a partial type when it cannot confirm which overload would run.
- **Check the advice when you apply it.** The review compares the types and the calls around a variable before it
  reports one, but this is no guarantee. A variable inside a lambda whose parameter has no type written can decide which
  overload is called. The review binds the code once more with the change and leaves the variable alone when another
  method, constructor or indexer would be chosen. That includes a lambda that another lambda gives back with a `return`
  statement.
- **Changed lines.** A review of a change reports a variable when a changed line touches its declaration, or the header
  of its `foreach` or `using`. An edit in the body of the loop does not bring it up.
- **Suppressions.** CommitFence still checks variables under `#pragma warning disable IDE0007` or `[SuppressMessage]`.
  Put `// commitfence:allow IDE0007: the reason` on the line of the variable or alone on the line immediately above.
- **Nothing is rewritten.** A finding offers no fix, and the review never changes a declaration.

## Excluded folders

Every review leaves out two kinds of folder: three that are always skipped, and the ones you list.

**Always skipped.** Folders named `.git`, `bin` and `obj`, at any depth of the repository, hold what git and the build
write. You do not list them, and no setting brings them back. This is so even when git tracks files in them: a file
committed under `bin/`, for example, is not reviewed, and a change to it is neither checked nor blocked. Keep code that
should be reviewed in a folder with another name. The whole name has to match, so `binary` is reviewed; capitals make no
difference on Windows, and on Linux and macOS `Bin` is another folder and is reviewed. Folders above the repository do
not count: a repository kept in a folder named `bin` is reviewed as usual.

**The ones you list,** such as a folder of generated code. This saved list is empty until you add to it, and the three
folders above are not shown in it. From the repository root, use these commands to manage `excludeFolders` in
`commitfence.json`. They preserve other settings and use the standard file layout. Quote each pattern to prevent the
shell from expanding it.

```
commitfence settings exclude-folder "**/Generated"
commitfence settings exclude-folder "src/Generated"
commitfence settings show
commitfence settings include-folder "src/Generated"
```

- `**/Generated` leaves out every folder named `Generated`, at any depth, the repository's top included.
- `src/Generated` is a literal path from the repository's top: that one folder and everything under it.
- Back slashes count as forward slashes and a trailing slash is dropped. A rooted path, a drive, a `.` or `..` part, or
  any other wildcard is refused with the reason, and nothing is written.
- `include-folder` removes the pattern exactly as it was saved; another saved pattern that covers the same folder stays.
  Adding a pattern already saved, or removing one that is not, changes nothing and says so.
- `settings show` lists the saved patterns under the strictness; with none it prints what it always did.
- Both kinds are left out of `review --all`, `--files`, `--staged`, `--unstaged`, `--push` and `--base`, of the Git hooks
  and of every review in the app. A file in an excluded folder is left out even when `--files` names it.
- Adding or removing a pattern leaves every other setting as it was, including a `requires` that the team supplied.

## Building

```
dotnet build CF.slnx
dotnet run --project App/CF.App
dotnet run --project App/CF.Cli -- --version
dotnet test CF.slnx
```

Requires the .NET 11 SDK. The tests are xUnit; a few of them run real git, so they need `git` on the
`PATH`. CI builds and runs them on Windows, Linux and macOS on every push.

## Repository

| Folder | What |
|---|---|
| `App/CF.App` | The desktop app (Avalonia) |
| `App/CF.Cli` | The command line (`commitfence`) |
| `Dependencies/CF.Core` | The review, the rules and the ports to the outside world |
| `Dependencies/CF.Adapters` | The ports' real work: git, files, processes |
| `Dependencies/CF.Languages.CSharp` | C#: the catalog, the syntax and the analysis with Roslyn |
| `Dependencies/CF.Composition` | Puts the parts together for both programs |
| `Tests/CF.Tests` | The tests of the review, the rules, the analysis and the updater (xUnit) |
| `Tests/CF.App.Tests` | The tests of the app, run without a display (xUnit, Avalonia headless) |
| `.github/` | CI and the release workflow |

## Releases

Each release on GitHub has its notes and the downloads for Windows (x64, ARM64), Linux (x64) and macOS (x64, Apple
silicon): the app, self-contained, with the command line beside it, and the command line alone, which uses the installed
.NET 11 runtime. Each has `LICENSE`, `THIRD-PARTY-NOTICES.md` and a `licenses` folder, and a signed `SHA256SUMS.txt`
covers them all. The programs are not signed with Windows' or Apple's own programmes yet, so Windows warns the first
time, and macOS blocks the app the first time:
open it once, then go to System Settings > Privacy & Security and choose **Open Anyway**. On macOS 14 or earlier,
right-click the app and choose **Open** instead.

To publish a release, commit the version's notes in `CHANGELOG.md` under `## <VERSION> — <date>`, push the tag
`v<VERSION>` and create a draft release for that tag. The release workflow checks the tag against `VERSION`, builds
the downloads, signs the checksums and tests the Linux installer. It publishes the draft with the changelog notes
only after all 12 uploaded files match the local build. An older release finishing late leaves Latest unchanged.

## License

CommitFence is one of [The Sharp Factory](https://www.thesharpfactory.com) products, written by Jonathan Alfaro (JAM)
and released under the [MIT License](LICENSE). It includes third-party
code under its own licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
