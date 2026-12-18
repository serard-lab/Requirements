#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop

function New-LocalNuGetFeed {
    <#
    .SYNOPSIS
    Packs projects of a workspace into its local NuGet feed and returns the path of each new package.
    .DESCRIPTION
    Packing runs in a container that sees the sources read-only. The packages go to the
    Registries/.nuget/feed folder of the workspace, whose nuget.config takes RaC.* only from there.
    .PARAMETER WorkspaceRoot
    Repository that holds the src folder and its Registries/.nuget folder.
    .PARAMETER Engine
    Container engine. auto takes RAC_ENGINE, then .container.yaml, then the first one that answers.
    .PARAMETER Image
    Image with a .NET SDK that supports every framework of the packed projects.
    .PARAMETER Version
    Package version. Defaults to 0.1.0-local.<UTC timestamp>.
    .PARAMETER Project
    Projects under src to pack, in this order. Defaults to RaC.Sdk, RaC.Graph, RaC.Frontend and RaC.Compiler, which depends
    on the other three: a package names the version of the run for the projects it references, so they are packed together.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto',
        [string]$Image = 'mcr.microsoft.com/dotnet/sdk:11.0',
        [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
        [string]$Version = ('0.1.0-local.' + [DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),
        [ValidatePattern('^[A-Za-z0-9.]+$')][string[]]$Project = @('RaC.Sdk', 'RaC.Graph', 'RaC.Frontend', 'RaC.Compiler')
    )
    $engineName = Resolve-ContainerEngine -Engine $Engine -WorkspaceRoot $WorkspaceRoot

    # The .NET file calls below ignore PowerShell's current location, so the root must be absolute.
    $root = (Get-Item -LiteralPath $WorkspaceRoot -Force).FullName
    foreach ($name in $Project) {
        if (-not (Test-Path -LiteralPath (Join-Path $root "src/$name/$name.csproj") -PathType Leaf)) { throw "No project src/$name/$name.csproj." }
    }
    $feed = Join-Path $root 'Registries/.nuget/feed'
    if (-not $PSCmdlet.ShouldProcess($feed, "Pack $($Project -join ', ') $Version with $engineName")) { return }
    # One confirmation covers the whole operation, not every file that it copies.
    $ConfirmPreference = 'None'

    $container = New-SourceContainer -Engine $engineName -WorkspaceRoot $root -Image $Image -Output $feed
    try {
        foreach ($name in $Project) {
            Invoke-ContainerEngine $engineName @(
                'exec', '-w', '/work', $container,
                'dotnet', 'pack', "src/$name", '-c', 'Release', '-o', '/out', '--nologo', '-v', 'quiet', "-p:Version=$Version"
            ) | Out-Host
        }
    }
    finally {
        & $engineName rm -f $container | Out-Null
    }

    foreach ($name in $Project) {
        $package = Join-Path $feed "$name.$Version.nupkg"
        if (-not (Test-Path -LiteralPath $package -PathType Leaf)) { throw "Missing package $package." }
        Write-Output $package
    }
}

Export-ModuleMember -Function 'New-LocalNuGetFeed'
