#requires -Version 7.0
<#
.SYNOPSIS
Breaks an example's product on purpose, once per breakage, and checks that the expected criteria catch each one.
.DESCRIPTION
Each breakage replaces one text of a product file in a copy of the example, under .claude_tmp/breakages, and runs
rac test there. The criteria that it names must fail. The example itself is never changed. The breakages are in
<example>.breakages.json next to the example's folder: an array of objects with Name, File, Old, New and Expect, and
an optional Prepare: the arguments of a rac run on the copy, such as one that writes a code generator's output.
.PARAMETER Example
The example's folder, such as examples/Builder/Builder.Rust.
.PARAMETER Breakages
The breakage file, when it is not next to the example.
.PARAMETER Name
Wildcard pattern on the breakages' names. Defaults to every breakage.
.PARAMETER Rac
The rac executable. Defaults to .rac/bin/rac.
.PARAMETER ThrottleLimit
How many breakages run at once, each in its own copy of the example and its own container. Defaults to 1. The memory
of the container engine bounds it.
.EXAMPLE
./scripts/Test-Breakage.ps1 -Example examples/Builder/Builder.Rust
.EXAMPLE
./scripts/Test-Breakage.ps1 -Example examples/Builder/Builder.PowerShell -ThrottleLimit 3
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Example,
    [string]$Breakages,
    [string]$Name,
    [string]$Rac,
    [ValidateRange(1, 16)][int]$ThrottleLimit
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-Breakage.psm1')) -ErrorAction Stop
Test-Breakage -WorkspaceRoot (Split-Path $PSScriptRoot -Parent) @PSBoundParameters
