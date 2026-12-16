#requires -Version 5.1
<#
.SYNOPSIS
Builds the rac command in a container and puts it in .rac/bin.
.DESCRIPTION
The host needs only Podman or Docker. The result is one executable that carries its own .NET runtime. On Linux
and macOS without PowerShell, use scripts/initialize-rac.sh.
.PARAMETER Engine
Container engine. Defaults to auto, which takes RAC_ENGINE, then the engine in .container.yaml, then the first
one that answers.
.PARAMETER Image
Image with the .NET 11 SDK. Defaults to mcr.microsoft.com/dotnet/sdk:11.0.
.PARAMETER Runtime
.NET runtime identifier of the computer that will run rac. Defaults to this computer's.
.PARAMETER Destination
Folder that receives the executable. Defaults to .rac/bin.
.EXAMPLE
./scripts/Initialize-Rac.ps1
Builds rac for this computer. Then run .rac/bin/rac doctor.
.EXAMPLE
./scripts/Initialize-Rac.ps1 -Runtime linux-x64 -Destination artifacts/linux-x64
Builds rac for another system.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('auto', 'podman', 'docker')][string]$Engine,
    [string]$Image,
    [ValidatePattern('^(win|linux|linux-musl|osx)-(x64|arm64)$')][string]$Runtime,
    [string]$Destination
)
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'lib/Initialize-Rac.psm1')) -ErrorAction Stop
Initialize-Rac -WorkspaceRoot (Split-Path $PSScriptRoot -Parent) @PSBoundParameters
