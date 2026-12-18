#requires -Version 7.0
<#
.SYNOPSIS
Checks that a product of each language can use another one through the local registry.
.DESCRIPTION
tests/Registries/<language> holds two small workspaces: the product of App uses the product of Base. For each language,
the script checks in containers that App fails while Base is not published, passes once it is, sees a change that is
published under the same version, can be published itself, and that Base is never looked up in the public registry.
It works on a copy in .rac with its own registry, so Registries does not change. Returns one object per language, and
throws when a check fails.
.PARAMETER Target
Languages to check, such as rust. Defaults to every folder of tests/Registries.
.PARAMETER Rac
The rac executable. Defaults to the one that scripts/Initialize-Rac.ps1 builds in .rac/bin.
.EXAMPLE
./scripts/Test-Registry.ps1
.EXAMPLE
./scripts/Test-Registry.ps1 -Target rust, php
#>
[CmdletBinding()]
param(
    [string[]]$Target,
    [string]$Rac
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Registry.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-Registry @PSBoundParameters
