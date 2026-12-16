# AGENTS.md

## Repository language

Use English only for all written and spoken communication in this repository, regardless of the language of the request. This includes replies, questions, progress updates and voice responses.

Write documentation, code identifiers, comments, diagnostics, test descriptions and commit messages in English.

## Commands are reusable scripts

Treat every command as a reusable script. Before running a command, look for a script in `scripts/` that already does the job, and extend it if it nearly does. Otherwise write the script, then run it. One-off read-only inspection, such as `git status`, a file listing or a search, needs no script.

Each script has two parts:

- `scripts/<Verb-Noun>.ps1` is a facade. It holds the comment-based help and the typed parameters, imports its module and forwards the parameters to one exported function. It contains no other logic.
- `scripts/lib/*.psm1` holds all the logic, so that other scripts and modules can use it without the facade. Put logic that several scripts need in a shared module instead of copying it.

In the modules:

- Export only the functions meant for reuse, with `Export-ModuleMember`.
- Take inputs such as the workspace root as parameters. Do not depend on the facade, the current directory or interactive input.
- Return objects and throw on failure. Do not call `exit`.
- Support `-WhatIf` in functions that change files or external state, and declare it in the facade too.

Follow `scripts/Update-Packages.ps1` and `scripts/lib/Update-Packages.psm1` for the split between facade and module.

## Temporary files

Write every temporary file in `.claude_tmp/` at the root of the workspace: scratch scripts, intermediate results, logs, copies of folders and test output. Do not use the system's temporary folder, such as `%TEMP%`, `/tmp` or `C:/Users/<user>/AppData/Local/Temp/claude/`. Git ignores `.claude_tmp/`. Delete what you no longer need: `scripts/Clear-ClaudeTemp.ps1` empties the folder, and `-OlderThan` spares what a running command still writes.
