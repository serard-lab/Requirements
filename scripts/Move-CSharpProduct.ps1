#requires -Version 7.0
<#
.SYNOPSIS
Groups the C# projects of an example in one folder, as the example's other languages have theirs.
.DESCRIPTION
Moves <Name>.CSharp and the <Name>.CSharp.* projects beside it, such as the tests and the source generator, into
examples/<Name>/<Name>.CSharp, under the same names. Their bin and obj folders are deleted, since the next build makes
them again. The references from outside the group, such as the .Rac project's and the solution's, are left to update.
An example already grouped is left as it is.
.PARAMETER Example
The example's folder, such as examples/Builder.
.EXAMPLE
./scripts/Move-CSharpProduct.ps1 -Example examples/Builder -WhatIf
Shows what would move.
.EXAMPLE
./scripts/Move-CSharpProduct.ps1 -Example examples/Result
Moves Result.CSharp and Result.CSharp.Tests into examples/Result/Result.CSharp.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Example
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Move-CSharpProduct.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Move-CSharpProduct @PSBoundParameters
