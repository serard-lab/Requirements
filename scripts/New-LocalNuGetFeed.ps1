#requires -Version 5.1
<#
.SYNOPSIS
Packs the publishable RaC libraries into a local NuGet feed under .nuget, which Git ignores.
.DESCRIPTION
Packing runs in a Podman or Docker container, so the host needs no .NET SDK. The container sees the
sources read-only and can write only to the feed. Each run adds a new prerelease version, because
NuGet caches a package by version and would not notice new content under an old one. Existing packages
are kept. A nuget.config next to the feed maps RaC.* to the feed and everything else to nuget.org.
.PARAMETER Engine
Container engine. Defaults to auto, which takes RAC_ENGINE, then the engine in .container.yaml, then the first
one that answers.
.PARAMETER Image
Image with a .NET SDK that supports every framework of the packed projects. Defaults to
mcr.microsoft.com/dotnet/sdk:11.0.
.PARAMETER Version
Package version. Defaults to 0.1.0-local.<UTC timestamp>.
.PARAMETER Project
Projects under src to pack. Defaults to RaC.Sdk and RaC.Graph.
.EXAMPLE
./scripts/New-LocalNuGetFeed.ps1
Packs RaC.Sdk and RaC.Graph into .nuget/feed.
.EXAMPLE
./scripts/New-LocalNuGetFeed.ps1 -WhatIf
Shows what would be packed, without creating a container or writing files.
.EXAMPLE
dotnet restore --configfile .nuget/nuget.config
Restores a project that uses the local packages.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('auto', 'podman', 'docker')][string]$Engine,
    [string]$Image,
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')][string]$Version,
    [ValidatePattern('^[A-Za-z0-9.]+$')][string[]]$Project
)
# Only the parameters that the caller gave are forwarded, so their defaults live in the module alone.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/New-LocalNuGetFeed.psm1')) -ErrorAction Stop
New-LocalNuGetFeed -WorkspaceRoot (Split-Path $PSScriptRoot -Parent) @PSBoundParameters
