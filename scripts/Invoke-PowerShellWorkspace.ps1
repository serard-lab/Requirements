#requires -Version 7.0
<#
.SYNOPSIS
Runs the build.ps1 of a PowerShell workspace on this computer, as rac test runs it in its container.
.DESCRIPTION
Copies the repository's local registry, Registries/.powershell/feed, to the workspace's .rac/registry as rac does, then
runs build.ps1 with the installed pwsh, Pester and PSScriptAnalyzer. This is quicker than rac test, which builds and
runs a container for each version: use it while writing a PowerShell example, and rac test or scripts/Test-Example.ps1
to check it. Returns the exit code and the output of build.ps1, and throws when it fails.
.PARAMETER Path
The PowerShell workspace, such as examples/Builder/Builder.PowerShell.
.PARAMETER Task
The tasks of build.ps1, such as Analyze or Test. Defaults to those of build.ps1.
.EXAMPLE
./scripts/Invoke-PowerShellWorkspace.ps1 -Path examples/Builder/Builder.PowerShell -Task Test
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Path,
    [string[]]$Task
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Invoke-PowerShellWorkspace.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Invoke-PowerShellWorkspace @PSBoundParameters
