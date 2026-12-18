#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Test-ContainerEngine {
    <#
    .SYNOPSIS
    Tells whether a container engine is installed and answers.
    #>
    [CmdletBinding()]
    [OutputType([bool])]
    param([Parameter(Mandatory)][string]$Name)
    if (-not (Get-Command $Name -CommandType Application -ErrorAction SilentlyContinue)) { return $false }
    # Windows PowerShell turns redirected native error output into errors, which Stop would raise here.
    $ErrorActionPreference = 'Continue'
    & $Name info *> $null
    return $LASTEXITCODE -eq 0
}

function Resolve-ContainerEngine {
    <#
    .SYNOPSIS
    Returns the name of a container engine that answers, and throws when there is none.
    .PARAMETER Engine
    Container engine. auto takes RAC_ENGINE, then the engine in the workspace's .container.local.yaml, then in its
    .container.yaml. When none names one, it takes the first one that answers, Podman then Docker.
    .PARAMETER WorkspaceRoot
    Folder that holds .container.yaml. Only the engine is read from it, so the engine's default machine is used.
    .container.local.yaml beside it, which Git ignores, comes first.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto',
        [string]$WorkspaceRoot
    )
    if ($Engine -eq 'auto' -and $env:RAC_ENGINE) {
        if ($env:RAC_ENGINE -notin 'podman', 'docker') { throw "RAC_ENGINE is '$env:RAC_ENGINE'. Use podman or docker." }
        $Engine = $env:RAC_ENGINE
    }
    if ($Engine -eq 'auto' -and $WorkspaceRoot) {
        # PowerShell has no YAML parser. rac reads the files strictly; this needs one line of them.
        foreach ($name in '.container.local.yaml', '.container.yaml') {
            $file = Join-Path $WorkspaceRoot $name
            if ((Test-Path -LiteralPath $file -PathType Leaf) -and
                [IO.File]::ReadAllText($file) -match '(?m)^[\s{]*["'']?engine["'']?\s*:\s*["'']?(podman|docker)\b') {
                $Engine = $Matches[1]
                break
            }
        }
    }
    $candidates = if ($Engine -eq 'auto') { 'podman', 'docker' } else { $Engine }
    $name = $candidates | Where-Object { Test-ContainerEngine $_ } | Select-Object -First 1
    if (-not $name) { throw "No container engine answers ($($candidates -join ', ')). Start one and try again." }
    return $name
}

function Invoke-ContainerEngine {
    <#
    .SYNOPSIS
    Runs a container engine command, returns its output and throws when it fails.
    .PARAMETER Engine
    Engine name returned by Resolve-ContainerEngine.
    .PARAMETER ArgumentList
    Arguments, passed as an array so that PowerShell does not bind options such as -v or -w itself.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Engine,
        [Parameter(Mandatory)][string[]]$ArgumentList
    )
    & $Engine @ArgumentList
    if ($LASTEXITCODE -ne 0) { throw "'$Engine $($ArgumentList -join ' ')' failed with exit code $LASTEXITCODE." }
}

function New-SourceContainer {
    <#
    .SYNOPSIS
    Starts a container that sees the workspace's .NET sources, and returns its ID. The caller removes it.
    .DESCRIPTION
    The root Directory.* files, the src folder and the package registries are mounted read-only in /work. Builds write to /work/artifacts,
    inside the container. Only /out, the output folder, is writable on the host.
    .PARAMETER Engine
    Engine name returned by Resolve-ContainerEngine.
    .PARAMETER WorkspaceRoot
    Repository that holds the src folder.
    .PARAMETER Image
    Image with a .NET SDK.
    .PARAMETER Output
    Host folder to mount as /out. It is created when it is missing.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)][string]$Engine,
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Image,
        [Parameter(Mandatory)][string]$Output
    )
    if (-not $PSCmdlet.ShouldProcess($Image, "Start a container with the sources of $WorkspaceRoot")) { return }
    $root = (Get-Item -LiteralPath $WorkspaceRoot -Force).FullName
    $out = (New-Item -ItemType Directory -Force -Path $Output).FullName
    $arguments = @('run', '--detach', '--stop-timeout', '0', '--user', '0:0', '--security-opt', 'label=disable', '--workdir', '/work',
        '--env', 'UseArtifactsOutput=true', '--env', 'ArtifactsPath=/work/artifacts',
        '--volume', 'rac-cache-nuget:/var/cache/rac/rac-cache-nuget', '--env', 'NUGET_PACKAGES=/var/cache/rac/rac-cache-nuget', '--mount', "type=bind,source=$out,target=/out")
    foreach ($item in @(Get-ChildItem -LiteralPath $root -File -Filter 'Directory.*') + @('src', 'Registries' | ForEach-Object { Get-Item -LiteralPath (Join-Path $root $_) })) {
        $arguments += '--mount', "type=bind,source=$($item.FullName),target=/work/$($item.Name),readonly"
    }
    return Invoke-ContainerEngine $Engine ($arguments + @('--entrypoint', 'sleep', $Image, 'infinity')) | Select-Object -Last 1
}

Export-ModuleMember -Function 'Test-ContainerEngine', 'Resolve-ContainerEngine', 'Invoke-ContainerEngine', 'New-SourceContainer'
