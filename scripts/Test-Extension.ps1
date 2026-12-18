#requires -Version 7.0
<#
.SYNOPSIS
Installs, bundles, type-checks and tests the VS Code extension of tools/vscode-rac.
.DESCRIPTION
Runs npm ci, then npm run build, check and test in tools/vscode-rac. Needs Node and the .NET SDK, which builds ShiftState.
The tests read .rac/trace.net10.0.json and .rac/trace.net11.0.json: run scripts/Test-Solution.ps1 -Checks first.
Returns one object per step, and throws with the output of the first step that fails.
.PARAMETER Step
The npm scripts to run after npm ci: build, check or test, always in that order. Defaults to all three.
.EXAMPLE
./scripts/Test-Extension.ps1
.EXAMPLE
./scripts/Test-Extension.ps1 -Step test
#>
[CmdletBinding()]
param(
    [ValidateSet('test', 'check', 'build')][string[]]$Step
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Extension.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-Extension @PSBoundParameters
