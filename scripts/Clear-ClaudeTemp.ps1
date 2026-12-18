#requires -Version 7.0
<#
.SYNOPSIS
Empties .claude_tmp, the folder of temporary files at the root of the workspace.
.DESCRIPTION
Deletes every file and folder in .claude_tmp and keeps the folder itself. Returns one object per item deleted.
.PARAMETER WorkspaceRoot
The repository. Defaults to this script's.
.PARAMETER OlderThan
Deletes only what was last changed at least this long ago, such as 01:00:00 for an hour, so that a running command
keeps its log. Zero, the default, deletes everything.
.PARAMETER Name
Only remove these exact file or folder names directly under .claude_tmp.
.EXAMPLE
./scripts/Clear-ClaudeTemp.ps1 -WhatIf
Lists what would be deleted.
.EXAMPLE
./scripts/Clear-ClaudeTemp.ps1 -OlderThan 00:10:00
Deletes what has not changed for ten minutes.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent),
    [TimeSpan]$OlderThan = [TimeSpan]::Zero,
    [ValidateNotNullOrEmpty()][string[]]$Name
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Clear-ClaudeTemp.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
Clear-ClaudeTemp @PSBoundParameters
