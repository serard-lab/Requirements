#requires -Version 7.0
<#
.SYNOPSIS
Runs every check of the design path: generation and inspection in each language, the payload exchange, the model
interchange with SysML2Tools and the ReqIF exchange.
.DESCRIPTION
rac is built once, then each script runs with it: Test-DesignGeneration with the plan of the Saga fixture that targets
the language, Test-DesignInspection, Test-PayloadExchange, Test-ModelInterchange and Test-ReqifExchange. Each check runs
to its end, whatever the others gave. Returns one object per check, with whether it passed, its duration and its
problems, and throws when one failed.
.PARAMETER Target
The languages of the generation, the inspection and the payload exchange. Defaults to all six.
.PARAMETER Framework
The framework of the rac that is built and run.
.PARAMETER Configuration
Build configuration of rac.
.PARAMETER NoBuild
Use the rac that is already built.
.PARAMETER PassThru
Return the objects even when a check failed, instead of throwing.
.EXAMPLE
./scripts/Test-DesignPath.ps1 -PassThru | Format-Table Check, Target, Passed, Seconds
#>
[CmdletBinding()]
param(
    [ValidateSet('csharp', 'php', 'powershell', 'python', 'rust', 'typescript')][string[]]$Target,
    [ValidateSet('net10.0', 'net11.0')][string]$Framework,
    [ValidateSet('Debug', 'Release')][string]$Configuration,
    [switch]$NoBuild,
    [switch]$PassThru
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-DesignPath.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-DesignPath @PSBoundParameters
