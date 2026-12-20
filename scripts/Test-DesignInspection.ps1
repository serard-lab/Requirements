#requires -Version 7.0
<#
.SYNOPSIS
Changes the C# that was generated from the Saga system, builds it, and takes the changes back to the system.
.DESCRIPTION
The tests of RaC.Modeling.Tests inspect C# as text, in memory. This script does it for real with the rac command, on a
copy of the Saga fixture under .rac/design-inspection: it accepts the designs, generates the C# of Orders, adds a public
operation to its component class and changes the type of a field of a shared message, and builds the result with the
.NET SDK of this computer. rac design inspect must then propose the operation as a refinement of Orders and the type as
an edit of the system text, and name Payments among those that the type concerns. After rac design apply, the system
text must differ by that one type, every other file of the models must keep its bytes, and inspect, derive and generate
must be clean. An export of the designs that nobody changed must also be clean. Returns one object with the findings,
what was written and the problems, and throws when there is a problem.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration of rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER Keep
Leave the copy in place, to look at what was written.
.PARAMETER PassThru
Return the object even when there is a problem, instead of throwing.
.EXAMPLE
./scripts/Test-DesignInspection.ps1
.EXAMPLE
./scripts/Test-DesignInspection.ps1 -Keep -PassThru | Format-List
#>
[CmdletBinding()]
param(
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$Keep,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-DesignInspection.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-DesignInspection @PSBoundParameters
