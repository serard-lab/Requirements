#requires -Version 7.0
<#
.SYNOPSIS
Generates the C# of a plan from the designs of a system that has no code, builds it and runs its pending checks.
.DESCRIPTION
The tests of RaC.Modeling.Tests compile what rac design generate writes in memory. This script does it for real, on a
copy of a system workspace under .rac/design-generation: it accepts the designs, generates the plan and the shared
packages that it imports, packs each package into the registry of the plan's workspace, builds the plan with the .NET SDK
of this computer and runs its tests. Each pending check must fail with its qualified ID and its reason. A second
generation must be clean and change no file. Returns one object with what was generated, the public types of the built
assembly, the tests and the problems, and throws when there is a problem.
.PARAMETER Manifest
The manifest of the workspace. Defaults to the Saga fixture of tests/RaC.Modeling.Tests.
.PARAMETER Plan
The plan to generate, by its ID or its name. Defaults to Orders.
.PARAMETER Target
The language. Only csharp is generated in this version of RaC.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration of rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER Keep
Leave the copy in place, to look at what was generated.
.PARAMETER PassThru
Return the object even when there is a problem, instead of throwing.
.EXAMPLE
./scripts/Test-DesignGeneration.ps1
.EXAMPLE
./scripts/Test-DesignGeneration.ps1 -Keep -PassThru | Format-List
#>
[CmdletBinding()]
param(
    [string]$Manifest,
    [string]$Plan,
    [ValidateSet('csharp')][string]$Target,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$Keep,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-DesignGeneration.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-DesignGeneration @PSBoundParameters
