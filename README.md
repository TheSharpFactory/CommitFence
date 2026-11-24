<p align="center">
  <img src="docs/images/logo.png" alt="The CommitFence logo: three pickets in purple, blue and green" width="96">
</p>

<h1 align="center">CommitFence</h1>

<p align="center">
  <a href="https://github.com/TheSharpFactory/CommitFence/releases/latest"><img src="https://img.shields.io/github/v/release/TheSharpFactory/CommitFence" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/TheSharpFactory/CommitFence" alt="MIT license"></a>
</p>

<p align="center">
  A code reviewer for C# that runs before a push and refuses it when the code breaks a rule your team wrote.<br>
  Free and open source.
</p>

<p align="center">
  <a href="https://github.com/TheSharpFactory/CommitFence/releases/latest"><strong>Download</strong></a> ·
  <a href="https://github.com/TheSharpFactory/CommitFence/issues">Questions and bugs</a>
</p>

CommitFence reads what a push would send, builds the changed projects with your own compiler, and judges the code
against the rules in `commitfence.json` and the rules your `.editorconfig` already sets. A rule that blocks stops the
push, with the file, the line and the reason. Only what the push touches is judged, so an old breach in code you did
not change never stops you. It comes as a command line, for the `pre-push` hook, and an app, to write and try rules
and to read a review.

## Try it

1. **Download** the [latest release](https://github.com/TheSharpFactory/CommitFence/releases/latest):
   `CommitFence-win-x64.zip` holds the app with the command line beside it; `commitfence-cli-win-x64.zip` holds the
   command line alone. Unzip it. It is self-contained, so you do not need .NET to run it.
2. **Install the command line** for your user: run `commitfence install`. It records where the program is and puts its
   folder on your `PATH`.
3. **Set a repository up:** in the repository, run `commitfence init`. It writes a `commitfence.json` with no rules and
   prints the line to put first in the repository's `pre-push` hook (with husky, the file `.husky/pre-push`):

   ```
   "$(git config --get commitfence.path)" review --hook pre-push "$@" || exit $?
   ```
4. **Add a rule** (below), then push. A push that breaks a rule that blocks is refused and says why.
5. **The app:** start `commitfenceapp.exe` from a terminal in the repository's folder, or give it the folder as its
   argument. It opens on the Rules screen.

You can review without the hook: `commitfence review --push` says what the hook would say for the current branch.

## A quick look

**Rules.** The team's rules and the rules of `.editorconfig`, each as a sentence you can edit. Try it, under the rule,
runs the rule on the code you type or paste and marks each place that breaks it, follows it or is not covered.

![The Rules screen: four team rules in a list, and the page of the rule "No braces around a single-line if" with its sentence and the code it was tried on](docs/images/rules-screen.png)

**Review.** What the push would send: the verdict, every finding under its file with the code around it, and the files
of the push.

![The Review screen after a refused push: two findings block it and one only warns, with the code of the first finding](docs/images/review-screen.png)

## The command line

| Command | What it does |
|---|---|
| `commitfence install [--print] [--no-path]` | Sets the program up for your user |
| `commitfence init` | Starts `commitfence.json` in a repository and prints the hook line |
| `commitfence catalog [<language> [<artifact type>]]` | Lists what a rule can be about and the properties it can look at |
| `commitfence rules list`, `show <id>` | Lists the rules, or shows one, including the rules `.editorconfig` sets |
| `commitfence rules add`, `set`, `copy`, `remove` | Writes, changes, copies and removes a team rule |
| `commitfence rules enable`, `disable`, `severity <id> block\|warn` | Switches a rule, or chooses whether it blocks or only warns |
| `commitfence rules try <id> [<file>]` | Runs a rule on a file, or on standard input |
| `commitfence review --push` | Reviews what a push of the current branch would send |
| `commitfence review --staged` | Reviews what is staged |
| `commitfence review --base <revision> [--head <revision>]` | Reviews a range of commits |
| `commitfence review --files <path>...` | Reviews the named files |
| `commitfence review --all [<folder or project file>]` | Reviews the whole of a folder, as of the last commit |
| `commitfence --version`, `--help` | The version and the usage |

`commitfence --help` has every option. Exit codes of `review`: 0 the push may go, 1 a rule that blocks is broken,
2 the review could not be completed, 3 wrong settings or a wrong command.

## What a rule is

A rule says what it is about, where it applies, and what the code must be. The rule "No braces around a single-line if"
reads: *for an if statement in C#, where it has one statement in its body and the body fits on one line, require that
braces is false.* It blocks the push. Written with the command line:

```
commitfence rules add TEAM010 --for if-statement --title "No braces around a single-line if" --where statementsInBody=1 --where bodyFitsOnOneLine=true --require braces=false
```

In `commitfence.json` it is:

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

`commitfence catalog csharp` lists what a rule can be about (an if statement, a method, a use of an API, and more) and
what it can look at in each. A rule can also forbid something altogether, apply only to some paths, and carry a message
and a reason. This repository's own `commitfence.json` holds the rules it is reviewed by.

## Good to know

- **Windows x64 downloads only, for now.** No download for other systems is made yet.
- **No self-update yet.** To update, download the new release and unzip it over the old one.
- **C# only.** Other languages are not reviewed.
- A review needs the .NET SDK on the machine that pushes, because it builds the changed projects. When the build cannot
  run, the review says so and the push is not allowed; it never passes a review it could not finish.
- The app screens Dashboard, Exemptions, Architecture, Settings and Doctor are shown but not built yet.
- The product never writes `.editorconfig`.

## Building

```
dotnet build CF.slnx
dotnet run --project App/CF.App
dotnet run --project App/CF.Cli -- --version
```

Requires the .NET 11 SDK. The checks are shell scripts, run against a published command line:

```
pwsh Tools/publish.ps1 -Output <folder>
bash Tools/check-all.sh <folder>/commitfence.exe
```

`Tools/package.ps1` builds the two downloads and their `SHA256SUMS.txt` into `artifacts/release`.

## Repository

| Folder | What |
|---|---|
| `App/CF.App` | The desktop app (Avalonia) |
| `App/CF.Cli` | The command line (`commitfence`) |
| `Dependencies/CF.Core` | The review, the rules and the ports to the outside world |
| `Dependencies/CF.Adapters` | The ports' real work: git, files, processes |
| `Dependencies/CF.Languages.CSharp` | C#: the catalog, the syntax and the build with Roslyn |
| `Dependencies/CF.Meaning` | The analyzer the team's compiler loads to learn what the code means |
| `Dependencies/CF.Composition` | Puts the parts together for both programs |
| `Tools/` | The checks (`checks/`, `smoke.sh`, `check-all.sh`), the check program of the app and the packaging |

## License

CommitFence is written by Jonathan Alfaro (JAM) and released under the [MIT License](LICENSE). It includes third-party
code under its own licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
