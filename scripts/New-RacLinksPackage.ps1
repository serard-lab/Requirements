#requires -Version 5.1
<#
.SYNOPSIS
Builds the RaC Links extension for VS Code and packs it into an offline VSIX under tools/vscode-rac/vsix_builds.
.DESCRIPTION
Runs the extension build, which needs Node.js and the packages from npm ci, then writes
rac-links-<version>.vsix in tools/vscode-rac/vsix_builds, replacing a previous package of the same
version. Git ignores that folder. The path of the package is returned.
.EXAMPLE
./scripts/New-RacLinksPackage.ps1
Builds the extension and writes the VSIX.
.EXAMPLE
./scripts/New-RacLinksPackage.ps1 -WhatIf
Shows which VSIX would be written, without building or writing.
.EXAMPLE
code --install-extension (./scripts/New-RacLinksPackage.ps1)
Builds the VSIX and installs it in VS Code.
#>
[CmdletBinding(SupportsShouldProcess)]
param()
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/New-RacLinksPackage.psm1')) -ErrorAction Stop
New-RacLinksPackage -WorkspaceRoot (Split-Path $PSScriptRoot -Parent) @PSBoundParameters
