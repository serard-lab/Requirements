#requires -Version 7.0
<#
.SYNOPSIS
Checks that the shared package of the messages, generated in each language, reads and writes every payload of the
system the same way.
.DESCRIPTION
On a copy of a system workspace under .rac/payload-exchange, the script accepts the designs, then generates in each
language a plan that imports the shared package Contracts. The package holds a codec of its messages and one test per
payload of models/payloads/<Message>/valid and invalid: a valid payload is read and written again, which must give the
same JSON value, and an invalid one must be refused. C# is built and tested with the .NET SDK of this computer; the
others run their linters and rac test in their containers. Every test must pass in every language: as all of them
agree on the same payloads, any two can exchange the messages. Returns one object per language with its linters, its
tests and its problems, and throws when there is a problem.
.PARAMETER Manifest
The manifest of the workspace. Defaults to the Saga fixture of tests/RaC.Modeling.Tests.
.PARAMETER Target
The languages to check. Defaults to all six.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration of rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER Keep
Leave the copy in place, to look at what was generated.
.PARAMETER PassThru
Return the objects even when there is a problem, instead of throwing.
.EXAMPLE
./scripts/Test-PayloadExchange.ps1
.EXAMPLE
./scripts/Test-PayloadExchange.ps1 -Target python, typescript -NoBuild -PassThru | Format-List
#>
[CmdletBinding()]
param(
    [string]$Manifest,
    [ValidateSet('csharp', 'php', 'powershell', 'python', 'rust', 'typescript')][string[]]$Target,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$Keep,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-PayloadExchange.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-PayloadExchange @PSBoundParameters
