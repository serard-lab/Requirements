#requires -Version 7.0
<#
.SYNOPSIS
Lists the toolchain images of the repository, one object per target, with the key of their cache.
.DESCRIPTION
Asks rac doctor for the image of each version of every rac.toolchain.json, the golden workspaces included, and says
whether the engine already has it. rac names the images that it builds after a digest of their Containerfile, so the key
of a target, a digest of the names of its images, changes when one of them does. The workflows of .github use it as the
key of the Actions cache that keeps the images. Builds tells the targets whose images run commands as they are built,
such as cargo install: only those are worth a cache, as the others only pull and copy images.
.PARAMETER Target
Targets to list, such as rust. Defaults to every target that a workspace uses.
.PARAMETER Rac
The rac that names the images: an executable, or rac.dll, which runs with dotnet. Defaults to the one that
scripts/Initialize-Rac.ps1 builds in .rac/bin.
.EXAMPLE
./scripts/Get-ToolchainImage.ps1 -Target rust | Select-Object -ExpandProperty Images
.EXAMPLE
./scripts/Get-ToolchainImage.ps1 -Rac src/RaC.Cli/bin/Release/net11.0/rac.dll | Format-List Target, Key
#>
[CmdletBinding()]
param(
    [string[]]$Target,
    [string]$Rac
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/ToolchainImage.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Get-ToolchainImage @PSBoundParameters
