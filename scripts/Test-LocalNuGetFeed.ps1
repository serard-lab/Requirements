#requires -Version 7.0
<#
.SYNOPSIS
Checks that a project outside the repository restores RaC.Compiler from the local NuGet registry and runs it.
.DESCRIPTION
A container sees only Registries/.nuget/feed, read-only, and starts with an empty NuGet cache. In it, a new project
references RaC.Compiler alone, so RaC.Sdk, RaC.Graph and Roslyn must come as the package's dependencies. The project is
restored, built for each framework and run: it uses the four and prints their versions. Returns one object per
framework, and throws when a step fails or a version differs. Pack first with scripts/New-LocalNuGetFeed.ps1.
.PARAMETER Engine
Container engine. Defaults to auto, which takes RAC_ENGINE, then the engine in .container.yaml, then the first one
that answers.
.PARAMETER Image
Image with a .NET SDK. Defaults to mcr.microsoft.com/dotnet/sdk:11.0. A framework whose runtime the image lacks runs on
its newest runtime.
.PARAMETER Version
Version of the RaC packages. Defaults to the newest RaC.Compiler in the feed.
.PARAMETER Framework
Frameworks of the consumer. Defaults to net10.0 and net11.0, those of RaC.Compiler.
.EXAMPLE
./scripts/New-LocalNuGetFeed.ps1; ./scripts/Test-LocalNuGetFeed.ps1
.EXAMPLE
./scripts/Test-LocalNuGetFeed.ps1 -Framework net11.0 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('auto', 'podman', 'docker')][string]$Engine,
    [string]$Image,
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')][string]$Version,
    [ValidateSet('net10.0', 'net11.0')][string[]]$Framework
)
# Only the parameters that the caller gave are forwarded, so their defaults live in the module alone.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Test-LocalNuGetFeed.psm1')) -ErrorAction Stop
$PSBoundParameters['WorkspaceRoot'] = Split-Path $PSScriptRoot -Parent
Test-LocalNuGetFeed @PSBoundParameters
