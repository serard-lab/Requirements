#requires -Version 7.0
<#
.SYNOPSIS
Pulls or builds the toolchain images that the container engine does not have yet, and can save them for a cache.
.DESCRIPTION
For each missing image of the repository's workspaces, the golden ones included, runs a command that does nothing with
rac, in a workspace and version that use the image: rac pulls or builds it as before any run, then checks the tools of
its target. With Path, writes every image of each target to <Path>/<target>.tar, which scripts/Import-ToolchainImage.ps1
loads on another computer. Returns one object per target, with the seconds that each image took. Add -Verbose to see
what rac and the engine print.
.PARAMETER Target
Targets to build, such as rust. Defaults to every target that a workspace uses.
.PARAMETER Rac
The rac that builds the images: an executable, or rac.dll, which runs with dotnet. Defaults to the one that
scripts/Initialize-Rac.ps1 builds in .rac/bin.
.PARAMETER Path
Folder to write the archives to, full or relative to the repository.
.EXAMPLE
./scripts/Build-ToolchainImage.ps1 -Target rust, php -WhatIf
Shows the images that would be built.
.EXAMPLE
./scripts/Build-ToolchainImage.ps1 -Target rust -Path .claude_tmp/images -Verbose | Format-List
Builds the Rust images that are missing and saves them to .claude_tmp/images/rust.tar.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string[]]$Target,
    [string]$Rac,
    [string]$Path
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/ToolchainImage.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Build-ToolchainImage @PSBoundParameters
