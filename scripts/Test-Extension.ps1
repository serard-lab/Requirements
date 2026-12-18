#requires -Version 7.0
<#
.SYNOPSIS
Installs, bundles, type-checks and tests the VS Code extension of tools/vscode-rac.
.DESCRIPTION
Runs npm ci, then npm run build, check and test in tools/vscode-rac. Needs Node and the .NET SDK, which builds ShiftState.
The tests read .rac/trace.net10.0.json and .rac/trace.net11.0.json: run scripts/Test-Solution.ps1 -Checks first.
Returns one object per step, and throws with the output of the first step that fails.
.PARAMETER Step
The npm scripts to run after npm ci, in order. Use editor alone to reuse an existing build and dependencies.
.PARAMETER ServerMode
Run host-test.js in an isolated VS Code Insiders profile after the npm steps, once per selected mode. Needs a Release build.
.PARAMETER CodePath
Path to the VS Code Insiders executable. Defaults to the local Insiders installation.
.PARAMETER DownloadCode
Download the Linux x64 build of VS Code Insiders into .claude_tmp for the CI runner.
.PARAMETER SkipInstall
Reuse the dependencies of a previous npm ci.
.EXAMPLE
./scripts/Test-Extension.ps1
.EXAMPLE
./scripts/Test-Extension.ps1 -ServerMode host,container
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('test', 'check', 'build', 'editor')][string[]]$Step,
    [ValidateSet('host', 'container')][string[]]$ServerMode,
    [string]$CodePath,
    [switch]$DownloadCode,
    [switch]$SkipInstall
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Extension.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-Extension @PSBoundParameters
