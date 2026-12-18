#requires -Version 5.1
<#
.SYNOPSIS
Runs the tests and the linters of each example in its container, and checks that both pass.
.DESCRIPTION
The examples are the workspaces of examples/ that rac test runs, those with a rac.toolchain.json. Every acceptance test
must pass, and the linters of the language must accept the files, as for a golden workspace. A product that an example
uses comes from the repository's Registries, so publish it first, as rac publish --workspace examples/Result/Result.Rust.
Returns one object per example, and throws with the problems when one of them fails.
.PARAMETER Name
Wildcard pattern on the example's folder name, such as Builder.* or *.Python. Defaults to every example.
.PARAMETER Path
Workspaces to check instead of those of examples/.
.PARAMETER Rac
The rac executable. Defaults to the one that scripts/Initialize-Rac.ps1 builds in .rac/bin.
.PARAMETER Publish
Publishes each example that passes to the repository's Registries, for the examples that use it. -WhatIf tests without
publishing.
.EXAMPLE
./scripts/Test-Example.ps1 -Name *.Python
.EXAMPLE
./scripts/Test-Example.ps1 -Name Result.Rust -Publish
./scripts/Test-Example.ps1 -Name Builder.Rust
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Name,
    [string[]]$Path,
    [string]$Rac,
    [switch]$Publish
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Example.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-Example @PSBoundParameters
