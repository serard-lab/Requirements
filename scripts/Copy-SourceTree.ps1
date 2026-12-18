#requires -Version 7.0
<#
.SYNOPSIS
Copies source files to another folder, and replaces texts in them, such as namespaces.
.DESCRIPTION
The replacements apply in the order given, so a longer text that contains a shorter one must come first. Each file keeps
its path below the source folder, unless -Rename gives another one. Returns one object per file, with the number of
replacements made in it.
.PARAMETER Source
The folder to copy from.
.PARAMETER Destination
The folder to copy to.
.PARAMETER Include
The paths to copy, relative to Source, with wildcards. Defaults to every file.
.PARAMETER Rename
Maps a path relative to Source to another path relative to Destination.
.PARAMETER Replace
An ordered dictionary of texts and their replacements.
.EXAMPLE
./scripts/Copy-SourceTree.ps1 -Source .claude_tmp/reference/Result/src/FrenchExDev.Net.Result -Destination examples/Result/Result.CSharp/Result.CSharp -Include *.cs -Replace ([ordered]@{ 'FrenchExDev.Net.Result' = 'Result.CSharp' })
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Destination,
    [string[]]$Include,
    [hashtable]$Rename,
    [System.Collections.Specialized.OrderedDictionary]$Replace
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Copy-SourceTree.psm1')) -ErrorAction Stop
Copy-SourceTree @PSBoundParameters
