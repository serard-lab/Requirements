#requires -Version 5.1
<#
.SYNOPSIS
Updates the image digests in every rac.toolchain.json and in the Containerfiles that they build.
.DESCRIPTION
For each image, the script asks its registry for the current digest of the same tag, and writes it when it
changed. It downloads no image and never changes a tag, so a version stays on its line. It returns one object
for each image. Registries that need an account are not supported. Run rac test --all afterwards.
.PARAMETER Workspace
Folder to search, with its subfolders. Defaults to the repository.
.PARAMETER ListNew
Also lists newer tags of the same form, such as 8.6-cli for 8.5-cli. Adding one to a file stays your decision.
.EXAMPLE
./scripts/Update-ToolchainImages.ps1 -WhatIf
Shows the old and new digests without writing.
.EXAMPLE
./scripts/Update-ToolchainImages.ps1 -ListNew | Format-List
Writes the digests and lists newer versions.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Workspace,
    [switch]$ListNew
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Update-ToolchainImages.psm1')) -ErrorAction Stop
if (-not $Workspace) { $PSBoundParameters['Workspace'] = Split-Path $PSScriptRoot -Parent }
Update-ToolchainImage @PSBoundParameters
