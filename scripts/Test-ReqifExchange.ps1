#requires -Version 7.0
<#
.SYNOPSIS
Exports the requirements of Saga as ReqIF from the system and from the C# specification, changes them as a requirements
tool does, and takes the changes back to both.
.DESCRIPTION
The tests of RaC.Modeling.Tests and RaC.Frontend.Exchange.Tests exchange ReqIF in memory and on fixtures. This script
does it with the rac command, on copies under .rac/reqif-exchange: the Saga fixture of tests/RaC.Modeling.Tests is
accepted and exported with rac design export --reqif, and a copy of the last build of examples/Saga/Saga.Rac is exported
with rac reqif export --spec SAGA. Both files must agree on SAGA:REQ-006. Each file is then saved as a tool saves it: a
new text and a new priority for REQ-006, and a new identifier for every element. Both inspections must propose those two
changes alone, and once applied, the doc and metadata of REQ-006 must be the only lines of the system text that changed,
its statement and its classification the only lines of the C#. A second inspection of each must be clean. Build
examples/Saga/Saga.Rac for the framework first. Returns one object with the findings, the changed lines and the
problems, and throws when there is a problem.
.PARAMETER Framework
The framework of the rac that is built and run, and of the build of Saga.Rac that is read.
.PARAMETER Configuration
Build configuration of rac and of Saga.Rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER Keep
Leave the copies in place, to look at what was written.
.PARAMETER PassThru
Return the object even when there is a problem, instead of throwing.
.EXAMPLE
./scripts/Test-ReqifExchange.ps1
.EXAMPLE
./scripts/Test-ReqifExchange.ps1 -NoBuild -Keep -PassThru | Format-List
#>
[CmdletBinding()]
param(
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$Keep,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-ReqifExchange.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-ReqifExchange @PSBoundParameters
