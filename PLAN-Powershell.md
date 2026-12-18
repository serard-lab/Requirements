# Plan: the PowerShell template pack, and the code the packs share

## Context

`src/` has template packs for C#, TypeScript, PHP, Python and Rust. PowerShell, the sixth target of
`PLAN-Scaffolding.md` (§3, §4, §8 step 7), has none. This plan adds `src/RaC.Templates.PowerShell`.

Adding it the way the other five were added would make a sixth copy of the same code, so the plan first moves that code
into the engine. It also fixes defects in the existing packs and tools that came up while checking the first version of
this plan.

`rac scaffold` does not exist yet: packs only plan files. The result is therefore visible through the tests and through
`scripts/Test-GoldenWorkspace.ps1`, as for the other packs.

Decided earlier: PowerShell 7.6 LTS **and** 7.7, and Pester **plus** PSScriptAnalyzer.

## What the recheck changed

| First plan | Now |
| --- | --- |
| Versions and image digests still to find | Known. `dotnet/sdk:10.0` ships pwsh 7.6.11 and `sdk:11.0` ships 7.7.1, a stable release. `CSharpPack` already pins both digests. Pester 6.3.0 and PSScriptAnalyzer 1.25.0 are the latest stable versions. |
| `Run.Exit = $true` in Pester | **Wrong.** Pester exits with the *number* of failures. On Linux, 256 failures give exit code 0, so the run would pass. 137 failures would be reported as "out of memory" by `ToolchainRunner`. `build.ps1` exits with 1 instead. |
| Lone surrogate becomes U+FFFD, as in Rust | **Wrong.** PowerShell can hold one, so it is written `` `u{d800} ``, as in C# and TypeScript. |
| No `BeforeAll` in the test, to please the analyzer | **Wrong target.** The developer's first real test would use `BeforeAll` and fail the lint step. The rule is excluded instead, and the test keeps the form in PLAN §3. |
| File `AcMap001.Tests.ps1` | `AC-MAP-001.Tests.ps1`, as PLAN §3 says. Pascal case also gives `AC-1-2` and `AC-12` the same file. |
| Find the ID in a JUnit name by its shape | Remove the `classname.` prefix. Pester reports `classname="RESULT"` and `name="RESULT.RESULT:AC-MAP-001"`. |
| Detect a lint failure by matching its text | The runner says which step failed, and the golden check reads that, for every language. |
| `Install-PSResource A; Install-PSResource B` | **Wrong.** A failed first install would be hidden. It needs `$ErrorActionPreference = 'Stop'`, in single quotes so that `sh` does not expand it. |
| Analyze the whole folder recursively | Skip names that begin with a dot: `.rac/` can hold copies of the workspace. |
| Rebuild `rac` "if needed" | Always needed: `Target.cs` changes, and the golden check runs `.rac/bin/rac`. |

## Step 1. Move shared code into `RaC.Scaffold`, with no change of output

The existing golden files and digests must not change. That is the proof that this step is safe.

- **`TemplatePack<TProfile>`**: the constructor that merges extra profiles into the built-in ones. Five identical copies today.
- **`Runtime(string Version, Image Image)`**: replaces `PhpRuntime`. PowerShell needs the same record.
- **`PackWorkspace<TVersion>`**: base of every `*Workspace`, with `Model`, `Version`, `Target`, `Runtimes` (lowest first) and `Containerfile(runtime)`. All five packs already use `toolchains/<target>-<version>.Containerfile`.
- **`GitAttributes<TWorkspace>` and `ToolchainFile<TWorkspace>`**: five copies each today. Each pack keeps its own `ToolchainImage`.
- **`StringLiteral`**: the loop that writes a quoted string, and the `Invisible` pattern. There are six copies, counting `Toml`. Each language gives its quote, its named escapes and its numeric form.
  - **This fixes a defect in all of them.** Invisible characters above U+FFFF, such as the tag characters at U+E0000, are copied as they are, because the check reads one UTF-16 unit at a time. `StringLiteral` reads whole characters. Add a test per language.
- **`Naming.FileName`**: returns an ID unchanged when `Naming.Kebab` accepts it.

PLAN §3.2 says the engine "holds no template". Reword it: the engine holds only the files that belong to RaC or Git rather than to a language. State in §6.2 that their output is MIT-0 too, because `RaC.Scaffold` itself is MIT.

## Step 2. Report which step failed

- `src/RaC.Toolchain/ToolchainRunner.cs`: after a failed step, write `Failed with exit code N: <command>`. Cover it in `RunnerTests`.
- `scripts/lib/Test-GoldenWorkspace.psm1`:
  - Only the last step, the tests, may fail. Today a failed `tsc` or lint step is noticed only when its message matches a pattern. The patterns stay, for languages that compile while testing.
  - `Read-TestResult` removes the `classname.` prefix from a JUnit name, and its help says so.

## Step 3. The PowerShell pack

`src/RaC.Templates.PowerShell/` has the same files as the PHP pack: `.csproj`, `LICENSE` (MIT-0), `PowerShellLanguage`,
`PowerShellPack`, `PowerShellProfile`, `powershell76/pester/` with `Templates/` and `Golden/result/`, and
`powershell77/pester/`, whose profile derives from 7.6 and overrides only `Version`.

| Version | Written for | Runs on |
| --- | --- | --- |
| `powershell76` | 7.6 | 7.6 and 7.7 |
| `powershell77`, the default, as the latest version is in the other packs | 7.7 | 7.7 |

Generated workspace:

```text
.gitattributes, rac.toolchain.json             the shared templates
build.ps1                                      -Task Analyze, Test (both by default)
PSScriptAnalyzerSettings.psd1                  errors and warnings, formatting rules, two exclusions with their reasons
requirements/Result.Requirements.g.psd1        Generated: Id, LocalId and Failure, by local ID
tests/AC-MAP-001.Tests.ps1 … 006               Scaffold, one per criterion
toolchains/powershell-<version>.Containerfile  the SDK image by digest, then both modules at exact versions, for all users
```

```powershell
BeforeAll {
    $Criteria = Import-PowerShellDataFile -LiteralPath (Join-Path $PSScriptRoot '../requirements/Result.Requirements.g.psd1')
}

Describe 'RESULT' {
    It 'RESULT:AC-MAP-001' -Tag 'AC-MAP-001' {
        throw $Criteria['AC-MAP-001'].Failure
    }
}
```

- **`Describe` takes the specification ID**, because the model has no feature yet.
- **`build.ps1`** requires the PowerShell version and both modules at their exact versions, so an older Pester on the host is never used. It creates `.rac/test-results/powershell`, writes JUnit there, and exits with 1 when the analyzer finds a problem, or when Pester's result is missing or not `Passed`.
- **Excluded analyzer rules**: `PSUseBOMForUnicodeEncodedFile`, because the catalogue has `—` and pwsh reads UTF-8 without a BOM, and `PSUseDeclaredVarsMoreThanAssignments`, because it does not follow a variable from `BeforeAll` to `It`.
- **`Literal`**: single quotes, with `'` and U+2018 to U+201B doubled, because PowerShell reads all of them as quotes. Text with control or invisible characters uses double quotes and backtick escapes, which also cover `$`, `` ` ``, `"` and U+201C to U+201E.
- **`Identifier`**: `-` becomes `_`. Keywords need no escape after `$` or `.`. No template uses it yet, but `ILanguage` requires it.

`src/RaC.Toolchain/Target.cs` gets the target `powershell`. It probes `pwsh --version` and the presence of each module, then runs `build.ps1 -Task Analyze` and `-Task Test` as two checks. It has no cache and no excluded folder, and sets `POWERSHELL_TELEMETRY_OPTOUT=1`.

Registration: `RaC.slnx`, and in `tests/RaC.Scaffold.Tests` the project reference, `Fixtures`, `PackTests` (generated files, list of packs, default version) and `LanguageTests`.

## Step 4. A `.gitignore` in every workspace: changes existing output

No pack generates one. Outside this repository, `.rac/` and the dependency folders would be committed, and Pester's
report names the user and the computer. Add a shared `GitIgnore` template with `.rac/` and each pack's own folders
(`bin/` and `obj/`, `node_modules/`, `vendor/`, `.venv/` and `__pycache__/`, `target/`).

It adds one golden file per profile and raises the generators: `ts7`, `csharp14` and `csharp15` to 1.2.0, and `php84`,
`php85`, `python315` and `rust1100` to 1.1.0. PowerShell starts at 1.0.0 with it. **This step is separate, so it can be dropped.**

## Step 5. Documentation

- `README.md`: the diagram and the license list. `THIRD-PARTY-NOTICES.md`: the list of packs.
- `PLAN-Scaffolding.md`: the project list, the real PowerShell output in §3, the changes to §3.2 and §6.2, the PowerShell rows of §4 and §8.1, and a state paragraph in §8 step 7.

## Still to confirm, in the container

1. `Install-PSResource` works in both SDK images. If not, use `Save-PSResource` or `Install-Module`.
2. PSScriptAnalyzer accepts the generated files with the formatting rules. It is not installed on this computer, so this has not been tried.

## Verification

1. After step 1: `dotnet test tests/RaC.Scaffold.Tests -c Release` passes on both frameworks with **no golden file and no digest changed**.
2. After step 2: `dotnet test tests/RaC.Toolchain.Tests -c Release`.
3. After steps 3 and 4: write the golden files by hand, then run `scripts/Update-PackDigest.ps1` and the tests again.
4. `scripts/Initialize-Rac.ps1`, then `scripts/Test-GoldenWorkspace.ps1` for **every** pack, because steps 1, 2 and 4 affect them all. For PowerShell, expect 12 failing tests for `powershell76` (6 on each version) and 6 for `powershell77`, each with its ID and reason, and no analyzer problem.
5. Check that the golden test notices a broken lint step: add an unformatted line to a copy of the workspace, and expect `Analyze` to be named as the failed step.
6. `rac test` on this repository.
