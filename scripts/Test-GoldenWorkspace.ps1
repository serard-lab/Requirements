#requires -Version 5.1
<#
.SYNOPSIS
Installs, compiles and runs each golden workspace of the template packs in its container.
.DESCRIPTION
The golden workspaces are the reviewed output of each profile, in src/RaC.Templates.<Target>/<version>/<profile>/Golden/<fixture>. Each one is
copied to .rac/golden and tested with rac test, which needs only Docker or Podman. Every step of rac test but the
last, the tests, must succeed. Every acceptance test must fail with its qualified ID and its reason, as a new
scaffold does, and the linters of the language must accept the files.
The product that a golden workspace uses is first published to a registry of the test. Returns one object per workspace, and stops with the
problems when one of them does not behave like that.
.PARAMETER Name
Wildcard pattern on target/version/profile/fixture, such as typescript/ts7/*. Defaults to every workspace.
.PARAMETER Path
Workspaces to test instead of the golden ones, such as those that rac scaffold has just written.
.PARAMETER Uses
With -Path: workspaces whose products the tested ones use, in the order to publish them, such as a Result scaffold for a
Builder scaffold. The run then publishes them to registries of its own instead of using the repository's.
.PARAMETER Rac
The rac executable. Defaults to the one that scripts/Initialize-Rac.ps1 builds in .rac/bin.
.EXAMPLE
./scripts/Test-GoldenWorkspace.ps1 -Name typescript/*
.EXAMPLE
./scripts/Test-GoldenWorkspace.ps1 -Path .claude_tmp/scaffold/Builder.Rust, .claude_tmp/scaffold/Builder.PHP
#>
[CmdletBinding()]
param(
    [string]$Name,
    [string[]]$Path,
    [string[]]$Uses,
    [string]$Rac
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-GoldenWorkspace.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-GoldenWorkspace @PSBoundParameters
