#requires -Version 7.0
<#
.SYNOPSIS
Shows what the formatter of a language would change in a folder, without changing it.
.DESCRIPTION
scripts/Test-GoldenWorkspace.ps1 says only that a formatter does not accept a workspace. This says what it would change:
Prettier for typescript, Ruff for python, at the versions that the golden workspaces are checked with, and
PSScriptAnalyzer's Invoke-Formatter for powershell, with the folder's PSScriptAnalyzerSettings.psd1, at the version that
scripts/Install-PowerShellTool.ps1 installs.
.PARAMETER Path
The folder whose sources to compare, such as .claude_tmp/scaffold/builder-ts.
.PARAMETER Target
typescript, python or powershell.
.EXAMPLE
./scripts/Compare-Formatting.ps1 -Path .claude_tmp/scaffold/builder-ts -Target typescript | ForEach-Object Diff
.EXAMPLE
./scripts/Compare-Formatting.ps1 -Path examples/Saga/Saga.PowerShell -Target powershell | ForEach-Object Diff
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidateSet('typescript', 'python', 'powershell')][string]$Target,
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent)
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Compare-Formatting.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
Compare-Formatting @PSBoundParameters
