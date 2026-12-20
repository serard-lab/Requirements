#requires -Version 7.4
<#
.SYNOPSIS
Installs, for the current user, the versions of Pester and PSScriptAnalyzer that the PowerShell pack pins.
.DESCRIPTION
The workspaces of the PowerShell pack import both modules at exact versions, which src/RaC.Templates.PowerShell/
PowerShellPack.cs names. The toolchain images install them; this script installs them on this computer, so that
build.ps1 runs outside a container too. A version that is already there is left alone. Returns one object per module
and version.
.PARAMETER Name
Only these modules, such as PSScriptAnalyzer. Defaults to both.
.EXAMPLE
./scripts/Install-PowerShellTool.ps1
.EXAMPLE
./scripts/Install-PowerShellTool.ps1 -Name PSScriptAnalyzer -WhatIf
#>
[CmdletBinding(SupportsShouldProcess)]
param([ValidateSet('Pester', 'PSScriptAnalyzer')][string[]]$Name)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Install-PowerShellTool.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Install-PowerShellTool @PSBoundParameters
