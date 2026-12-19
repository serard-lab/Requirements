#requires -Version 7.0
<#
.SYNOPSIS
Removes containers that rac runs, with their anonymous volumes, and returns them.
.DESCRIPTION
Named volumes, such as the build that rac keeps, stay. Use it for a container left behind, which holds its build volume:
the next server that uses it waits for it, then builds from the start in its own container.
.PARAMETER WorkspaceRoot
The repository, whose .container.yaml names the engine. Defaults to this script's.
.PARAMETER Name
Names or IDs of the containers, or their beginnings. Each must match exactly one container that rac runs.
.PARAMETER All
Removes every container that rac runs, those of a server still in use included.
.PARAMETER Engine
Container engine. auto takes RAC_ENGINE, then the workspace's .container.local.yaml and .container.yaml, then the first
engine that answers.
.EXAMPLE
./scripts/Remove-RacContainer.ps1 -Name rac-rac-6019380a -WhatIf
Shows which container would be removed.
.EXAMPLE
./scripts/Remove-RacContainer.ps1 -All
Removes every container that rac runs.
#>
[CmdletBinding(SupportsShouldProcess, DefaultParameterSetName = 'Name')]
param(
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent),
    [Parameter(Mandatory, ParameterSetName = 'Name')][ValidateNotNullOrEmpty()][string[]]$Name,
    [Parameter(Mandatory, ParameterSetName = 'All')][switch]$All,
    [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto'
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Remove-RacContainer.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
Remove-RacContainer @PSBoundParameters
