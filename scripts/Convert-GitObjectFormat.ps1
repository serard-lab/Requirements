#requires -Version 7.4
<#
.SYNOPSIS
Rebuilds the repository in another object format (sha256 or sha1), checks it, and can swap it in.
.DESCRIPTION
Git cannot change a repository's object format in place, and cannot push to a remote that uses the other format
("the receiving end does not support this repository's hash algorithm"). This script streams every branch and tag
into a new repository of the target format under StagingPath, then checks it: every converted ref must point to the
id recomputed from the original objects. Commits and tags get new ids, and their signatures are dropped. Refs that
point to a tree or a blob, such as tool checkpoints, are skipped and listed.
With -Swap, the remotes, the rest of the local configuration and the hooks are copied, the original .git is moved
to StagingPath\original.git, and the converted one takes its place. If the working tree does not match HEAD
afterwards, the swap is undone.
.PARAMETER WorkspaceRoot
The repository. Defaults to this script's.
.PARAMETER ObjectFormat
The target object format: sha256 (default) or sha1.
.PARAMETER StagingPath
An empty or missing folder for the new repository and the backup. Defaults to
.claude_tmp\git-object-format\<timestamp>. Clear-ClaudeTemp.ps1 deletes it, backup included.
.PARAMETER Swap
Replaces .git with the converted repository once it is checked.
.EXAMPLE
./scripts/Convert-GitObjectFormat.ps1
Builds and checks a sha256 copy of the repository, without touching .git.
.EXAMPLE
./scripts/Convert-GitObjectFormat.ps1 -Swap
Builds, checks and swaps in a sha256 copy, then the repository can be pushed to a sha256 remote.
.EXAMPLE
./scripts/Convert-GitObjectFormat.ps1 -Swap -WhatIf
Lists the refs that would be converted and skipped, without writing anything.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$WorkspaceRoot = (Split-Path $PSScriptRoot -Parent),
    [ValidateSet('sha1', 'sha256')][string]$ObjectFormat = 'sha256',
    [string]$StagingPath = '',
    [switch]$Swap
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Convert-GitObjectFormat.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = $WorkspaceRoot
if (-not $StagingPath) {
    $PSBoundParameters['StagingPath'] = [IO.Path]::Combine($WorkspaceRoot, '.claude_tmp', 'git-object-format', (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
Convert-GitObjectFormat @PSBoundParameters
