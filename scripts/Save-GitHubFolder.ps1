#requires -Version 7.0
<#
.SYNOPSIS
Downloads every file of a folder of a GitHub repository, at one commit, into a local folder.
.DESCRIPTION
Uses the GitHub CLI, gh. The files keep their paths below the folder, and a file that exists in the destination is
replaced. Returns one object per file.
.PARAMETER Repository
The repository, as owner/name.
.PARAMETER Ref
The commit, branch or tag. A commit gives the same files every time.
.PARAMETER Folder
The folder inside the repository, such as Net/FrenchExDev/Result.
.PARAMETER Destination
The local folder that receives the files.
.EXAMPLE
./scripts/Save-GitHubFolder.ps1 -Repository FrenchExDev/FrenchExDev -Ref 1cac1bd8ceb1ecb88d30b181e59839f4d960a4dc -Folder Net/FrenchExDev/Result -Destination .claude_tmp/reference/Result
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$Ref,
    [Parameter(Mandatory)][string]$Folder,
    [Parameter(Mandatory)][string]$Destination
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Save-GitHubFolder.psm1')) -ErrorAction Stop
Save-GitHubFolder @PSBoundParameters
