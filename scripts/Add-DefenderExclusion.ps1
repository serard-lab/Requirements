#requires -Version 5.1
<#
.SYNOPSIS
Excludes the workspace and the WSL distribution folders from Microsoft Defender (MsMpEng) real-time scanning.
.DESCRIPTION
The WSL folders are read from the registry, so the virtual disks of every distribution are covered, including
those that Podman and Docker Desktop create. Existing exclusions are kept and only missing ones are added. From a
session that is not elevated, the script restarts itself as administrator (Start-Process -Verb RunAs), which
shows a UAC prompt. -WhatIf needs no elevation and lists what would be added.
.PARAMETER Path
Further folders to exclude.
.PARAMETER NoWsl
Excludes only the workspace and the folders given with Path, not the WSL distributions.
.EXAMPLE
./scripts/Add-DefenderExclusion.ps1 -WhatIf
Lists the folders that would be excluded, without changing Defender.
.EXAMPLE
./scripts/Add-DefenderExclusion.ps1
Adds the missing exclusions, asking for elevation if needed.
.EXAMPLE
./scripts/Add-DefenderExclusion.ps1 -Path $env:USERPROFILE\.nuget\packages
Also excludes the NuGet package cache.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string[]]$Path,
    [switch]$NoWsl
)
# Only the parameters that the caller gave are forwarded, so their defaults live in the module alone.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Add-DefenderExclusion.psm1')) -ErrorAction Stop
Add-DefenderExclusion -WorkspaceRoot (Split-Path $PSScriptRoot -Parent) @PSBoundParameters
