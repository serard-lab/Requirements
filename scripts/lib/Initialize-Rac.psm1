#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop

function Get-HostRuntime {
    <#
    .SYNOPSIS
    Returns the .NET runtime identifier of this computer, such as win-x64.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param()
    $information = [Runtime.InteropServices.RuntimeInformation]
    $system = if ($information::IsOSPlatform([Runtime.InteropServices.OSPlatform]::Windows)) { 'win' }
    elseif ($information::IsOSPlatform([Runtime.InteropServices.OSPlatform]::OSX)) { 'osx' }
    elseif (Test-Path '/lib/ld-musl-*') { 'linux-musl' }
    else { 'linux' }
    return "$system-$($information::OSArchitecture.ToString().ToLowerInvariant())"
}

function Initialize-Rac {
    <#
    .SYNOPSIS
    Publishes the rac command in a container and returns the path of the executable.
    .PARAMETER WorkspaceRoot
    RaC repository.
    .PARAMETER Engine
    Container engine. auto takes RAC_ENGINE, then .container.yaml, then the first one that answers.
    .PARAMETER Image
    Image with the .NET 11 SDK.
    .PARAMETER Runtime
    .NET runtime identifier of the computer that will run rac.
    .PARAMETER Destination
    Folder that receives the executable, relative to the workspace root.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto',
        [string]$Image = 'mcr.microsoft.com/dotnet/sdk:11.0',
        [ValidatePattern('^(win|linux|linux-musl|osx)-(x64|arm64)$')][string]$Runtime = (Get-HostRuntime),
        [string]$Destination = '.rac/bin'
    )
    $root = (Get-Item -LiteralPath $WorkspaceRoot -Force).FullName
    $folder = [IO.Path]::GetFullPath([IO.Path]::Combine($root, $Destination))
    $name = if ($Runtime -like 'win-*') { 'rac.exe' } else { 'rac' }
    $engineName = Resolve-ContainerEngine -Engine $Engine -WorkspaceRoot $root
    if (-not $PSCmdlet.ShouldProcess((Join-Path $folder $name), "Build rac for $Runtime with $engineName")) { return }

    $container = New-SourceContainer -Engine $engineName -WorkspaceRoot $root -Image $Image -Output $folder
    try {
        Invoke-ContainerEngine $engineName @(
            'exec', '-w', '/work', $container, 'dotnet', 'publish', 'src/RaC.Cli', '-c', 'Release', '-f', 'net11.0', '-r', $Runtime,
            '--self-contained', '-p:PublishSingleFile=true', '-p:DebugType=none', '-o', '/out', '--nologo', '-v', 'quiet'
        ) | Out-Host
    }
    finally { & $engineName rm -f $container | Out-Null }
    Write-Output (Join-Path $folder $name)
}

Export-ModuleMember -Function 'Get-HostRuntime', 'Initialize-Rac'
