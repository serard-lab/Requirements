#requires -Version 7.0
<#
.SYNOPSIS
Writes the output digests of the template packs' versions after their golden files changed.
.DESCRIPTION
Runs the golden file test of tests/RaC.Scaffold.Tests, PackTests.OutputMatchesTheGoldenFiles. When the golden files
match the generated files byte for byte, each version whose output changed gets the digest that the verifier reports,
written in its declaration in src/RaC.Templates.*, such as TypeScriptPack.Ts7. When a golden file differs, is missing
or is extra, nothing is written and the problems are listed.
Raise the version's generator first: the script does not choose between major, minor and patch. It warns when the
generator is still the one of the last commit.
.PARAMETER WorkspaceRoot
The repository. Defaults to this script's.
.PARAMETER Framework
The framework to run the test on. The output is the same on each.
.EXAMPLE
./scripts/Update-PackDigest.ps1 -WhatIf
Shows the digests that would change, without writing.
.EXAMPLE
./scripts/Update-PackDigest.ps1 | Format-Table Pack, Version, Generator, New, Warning
Writes the new digests.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent),
    [string]$Framework = 'net11.0'
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Update-PackDigest.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
Update-PackDigest @PSBoundParameters
