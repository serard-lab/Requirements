#requires -Version 7.0
<#
.SYNOPSIS
Builds RaC.slnx and runs its test projects with the .NET SDK of this computer.
.DESCRIPTION
The quick check while working on RaC. rac test runs the same build and tests, and RaC.Checks too, in a container that
needs no SDK. Returns one object per test project and framework, and throws when the build or a test fails.
.PARAMETER Project
Wildcard patterns on the name of the test project, such as RaC.Scaffold* or *.CSharp.Tests. Defaults to RaC's own, in tests/,
and those of the examples' C# products, in examples/*/*.CSharp/. Saga.Tests has failing tests on purpose and runs alone.
.PARAMETER Framework
Frameworks to test. Defaults to both.
.PARAMETER Filter
Filter of dotnet test, such as FullyQualifiedName~FileWriterTests.
.PARAMETER Configuration
Build configuration.
.PARAMETER Checks
Also runs RaC.Checks on each framework, as rac test does, which writes the trace and the test results in .rac.
.EXAMPLE
./scripts/Test-Solution.ps1 -Project RaC.Scaffold* -Framework net11.0
.EXAMPLE
./scripts/Test-Solution.ps1 -Checks
#>
[CmdletBinding()]
param(
    [string[]]$Project,
    [ValidateSet('net10.0', 'net11.0')][string[]]$Framework,
    [string]$Filter,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$Checks
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Solution.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-Solution @PSBoundParameters
