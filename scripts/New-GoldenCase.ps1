#requires -Version 7.0
<#
.SYNOPSIS
Writes the golden files of a new golden case: what each profile of a template pack generates for a standard fixture.
.DESCRIPTION
Builds nothing: build the pack first, in Release. The files go to src/RaC.Templates.<Pack>/<version>/<profile>/Golden/<fixture>/,
where they become the pack's golden files, to review and to edit by hand. An existing case stays as it is unless -Force
is given. Then run ./scripts/Test-GoldenWorkspace.ps1 on the case and ./scripts/Update-PackDigest.ps1.
.PARAMETER Pack
The pack's project, by the end of its name: Rust, TypeScript, Python, PHP or CSharp.
.PARAMETER Fixture
A fixture of StandardFixtures.All, such as library.
.PARAMETER ProfileName
Only this profile of the pack, such as nextest. All of them by default.
.PARAMETER Version
Only the profiles of this version of the pack, such as php85. All versions by default.
.PARAMETER Force
Writes the case again when it exists.
.EXAMPLE
./scripts/New-GoldenCase.ps1 -Pack Rust -Fixture library -WhatIf
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Pack,
    [Parameter(Mandatory)][string]$Fixture,
    [string]$ProfileName,
    [string]$Version,
    [string]$Framework = 'net11.0',
    [string]$Configuration = 'Release',
    [switch]$Force,
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent)
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/New-GoldenCase.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
New-GoldenCase @PSBoundParameters
