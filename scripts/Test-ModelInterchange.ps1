#requires -Version 7.0
<#
.SYNOPSIS
Reads the system of a workspace with RaC and with an independent SysML tool, and compares what each resolved.
.DESCRIPTION
A reader and a writer of one library can share a bug. This script gives the same .sysml files to rac design facts, built
from this repository's sources, and to SysML2Tools, a .NET tool that shares no code with RaC, at the version that
THIRD-PARTY-NOTICES.md records. It compares the facts that both can state, and lists what the tool cannot state, so that
nothing passes for checked. The tool is installed under .rac/tools on first use. Returns the comparison, and throws when
the two readers disagree.
.PARAMETER Manifest
The manifest of the workspace. Defaults to the Saga fixture of tests/RaC.Modeling.Tests.
.PARAMETER ToolVersion
The version of SysML2Tools. Defaults to the tested one.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER PassThru
Return the comparison even when the readers disagree, instead of throwing.
.EXAMPLE
./scripts/Test-ModelInterchange.ps1
.EXAMPLE
./scripts/Test-ModelInterchange.ps1 -Manifest models/plans.yaml -PassThru | Select-Object -ExpandProperty OnlyRac
#>
[CmdletBinding()]
param(
    [string]$Manifest,
    [string]$ToolVersion,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-ModelInterchange.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-ModelInterchange @PSBoundParameters
