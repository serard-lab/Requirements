#requires -Version 7.0
<#
.SYNOPSIS
Writes the workspace that rac scaffold projects from a specification, with the rac of this repository's sources.
.DESCRIPTION
Builds the specification and src/RaC.Cli unless -NoBuild is given, then runs rac scaffold into -Out. Use it to try a
template pack on a real specification, then ./scripts/Test-GoldenWorkspace.ps1 -Path <Out> to compile, run and lint it.
.PARAMETER Spec
The specification's project or its folder, such as examples/Result/Result.Rac.
.PARAMETER Target
The language, such as rust, or all.
.PARAMETER Out
The folder to write, such as .claude_tmp/scaffold/result-rust. It must not exist unless -Force is given.
.PARAMETER ProfileName
Profiles as <target>/<version>/<profile>, such as rust/rust1100/nextest. The pack's default otherwise.
.EXAMPLE
./scripts/New-Scaffold.ps1 -Spec examples/Result/Result.Rac -Target rust -Out .claude_tmp/scaffold/result-rust -Force
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Spec,
    [Parameter(Mandatory)][string]$Target,
    [Parameter(Mandatory)][string]$Out,
    [string[]]$ProfileName,
    [string]$Framework = 'net11.0',
    [string]$Configuration = 'Release',
    [switch]$NoBuild,
    [switch]$Force,
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent)
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/New-Scaffold.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
New-Scaffold @PSBoundParameters
