#requires -Version 7.0
<#
.SYNOPSIS
Loads into the container engine the toolchain images that scripts/Build-ToolchainImage.ps1 saved.
.DESCRIPTION
Loads each .tar archive of a folder. rac then finds the images under their names and neither pulls nor builds them.
Returns one object per archive, with its images and the seconds that loading took.
.PARAMETER Path
Folder that holds the archives, full or relative to the repository.
.PARAMETER RemoveArchive
Deletes each archive once it is loaded, which frees its space on the disk.
.EXAMPLE
./scripts/Import-ToolchainImage.ps1 -Path .claude_tmp/images
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Path,
    [switch]$RemoveArchive
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/ToolchainImage.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Import-ToolchainImage @PSBoundParameters
