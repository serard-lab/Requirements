#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop
Import-Module (Join-Path $PSScriptRoot 'ToolchainFile.psm1') -ErrorAction Stop

# The rac to run: the one given, full or relative to the workspace, or the one that scripts/Initialize-Rac.ps1 builds.
function Resolve-RacCommand {
    param([Parameter(Mandatory)][string]$WorkspaceRoot, [string]$Rac)
    $path = if ($Rac) { [IO.Path]::GetFullPath($Rac, $WorkspaceRoot) } else { [IO.Path]::Combine($WorkspaceRoot, '.rac', 'bin', $IsWindows ? 'rac.exe' : 'rac') }
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "rac not found at $path. Run scripts/Initialize-Rac.ps1 first, or give -Rac." }
    return $path
}

# Runs rac, an executable or rac.dll, and returns its exit code with its standard output and error apart. Each line also
# goes to the verbose stream, so that a CI log can show what rac and the engine did.
function Invoke-RacCommand {
    param([Parameter(Mandatory)][string]$Rac, [Parameter(Mandatory)][string[]]$ArgumentList)
    $lines = if ($Rac.EndsWith('.dll')) { & dotnet $Rac @ArgumentList 2>&1 } else { & $Rac @ArgumentList 2>&1 }
    $exitCode = $LASTEXITCODE
    # The caller judges the exit code from the result. A GitHub Actions step, which fails on the last one, must not.
    $global:LASTEXITCODE = 0
    $output = [Collections.Generic.List[string]]::new()
    $errors = [Collections.Generic.List[string]]::new()
    foreach ($line in $lines) {
        if ($line -is [Management.Automation.ErrorRecord]) { $errors.Add("$line") } else { $output.Add("$line") }
        Write-Verbose "$line"
    }
    [pscustomobject]@{ ExitCode = $exitCode; Output = $output.ToArray(); Error = $errors.ToArray() }
}

# What the names of a target's images depend on in a workspace: its versions, its architecture and the Containerfiles
# that the versions build. Workspaces with the same one have the same images, so rac is asked once for them.
function Get-ImageSignature {
    param([Parameter(Mandatory)]$Toolchain, [Parameter(Mandatory)]$Layer, [Parameter(Mandatory)][string]$Workspace, [Parameter(Mandatory)][string]$Target)
    $parts = [Collections.Generic.List[string]]::new()
    $parts.Add($Target)
    foreach ($source in $Toolchain, $Layer) {
        foreach ($name in 'versions', 'arch') {
            if ($source.PSObject.Properties[$name]) { $parts.Add("$name=" + ($source.$name | ConvertTo-Json -Depth 10 -Compress)) }
        }
    }
    if ($Layer.PSObject.Properties['versions']) {
        foreach ($version in $Layer.versions.PSObject.Properties) {
            if (-not $version.Value.PSObject.Properties['build']) { continue }
            $file = [IO.Path]::Combine($Workspace, $version.Value.build)
            $parts.Add((Test-Path -LiteralPath $file -PathType Leaf) ? [IO.File]::ReadAllText($file).ReplaceLineEndings("`n") : "missing $file")
        }
    }
    return $parts -join "`n"
}

# Whether building the image of a version runs commands, such as cargo install, rather than only pulling images and
# copying from them: a version with setup commands, or whose Containerfile has a RUN instruction.
function Test-ImageRun {
    param([Parameter(Mandatory)]$Layer, [Parameter(Mandatory)][string]$Workspace, [Parameter(Mandatory)][string]$Version)
    if (-not $Layer.PSObject.Properties['versions'] -or -not $Layer.versions.PSObject.Properties[$Version]) { return $false }
    $spec = $Layer.versions.$Version
    if ($spec.PSObject.Properties['setup'] -and @($spec.setup).Count -gt 0) { return $true }
    if (-not $spec.PSObject.Properties['build']) { return $false }
    $file = [IO.Path]::Combine($Workspace, $spec.build)
    return (Test-Path -LiteralPath $file -PathType Leaf) -and [IO.File]::ReadAllText($file) -match '(?im)^\s*RUN\s'
}

function Get-ToolchainImage {
    <#
    .SYNOPSIS
    Returns the toolchain images of a workspace, one object per target, with the key of their cache.
    .DESCRIPTION
    Asks rac doctor for the image of each version of every rac.toolchain.json under the workspace, the golden workspaces of
    the template packs included. rac names an image that it builds after a digest of its Containerfile, such as
    localhost/rac-toolchain-rust:fd21f9e9be1325f6, so the names say what the images hold. The key of a target is a digest of
    the names of its images and of the processor's architecture: it changes when one of the images does, and only then.
    Each object has Target, Key, Builds and Images, and each image has Image, Present, Version, Runs and the Workspace that
    uses it first. Runs says that building the image runs commands, such as cargo install, which a cache saves. Builds says
    that one of the target's images does: the others only pull images and copy from them, which takes about as long as
    loading them from a cache.
    .PARAMETER WorkspaceRoot
    Repository to search.
    .PARAMETER Target
    Targets to list, such as rust. Defaults to every target that a workspace uses.
    .PARAMETER Rac
    The rac that names the images: an executable, or rac.dll, which runs with dotnet. Defaults to .rac/bin/rac.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Target,
        [string]$Rac
    )
    $Rac = Resolve-RacCommand -WorkspaceRoot $WorkspaceRoot -Rac $Rac
    $found = [ordered]@{}
    $asked = [Collections.Generic.HashSet[string]]::new()
    foreach ($file in Find-ToolchainFile -Path $WorkspaceRoot -IncludeGolden | Sort-Object) {
        $workspace = Split-Path $file -Parent
        $toolchain = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json
        # A workspace names its target. The repository's own file lists its targets, and rac asks which one.
        $targets = if ($toolchain.PSObject.Properties['target']) { @($toolchain.target) }
            elseif ($toolchain.PSObject.Properties['targets']) { @($toolchain.targets.PSObject.Properties.Name) } else { @() }
        foreach ($name in $targets | Where-Object { -not $Target -or $_ -in $Target }) {
            $layer = $toolchain.PSObject.Properties['targets'] ? $toolchain.targets.$name : $toolchain
            if (-not $asked.Add((Get-ImageSignature -Toolchain $toolchain -Layer $layer -Workspace $workspace -Target $name))) { continue }
            $run = Invoke-RacCommand $Rac @('doctor', '--json', '--workspace', $workspace, '--target', $name)
            # 1 is a problem of this computer, such as less memory than .container.yaml asks for: the images are still listed.
            if ($run.ExitCode -notin 0, 1) { throw "rac doctor failed in $workspace with exit code $($run.ExitCode): $($run.Error -join ' ')" }
            $images = ($run.Output -join "`n" | ConvertFrom-Json).images
            if (-not $found.Contains($name)) { $found[$name] = [ordered]@{} }
            foreach ($image in $images) {
                if ($found[$name].Contains($image.image)) { continue }
                $found[$name][$image.image] = [pscustomobject]@{ Image = $image.image; Present = $image.state -eq 'ready'; Version = $image.version
                    Runs = Test-ImageRun -Layer $layer -Workspace $workspace -Version $image.version; Workspace = $workspace }
            }
        }
    }
    foreach ($name in @($Target)) { if ($name -and -not $found.Contains($name)) { throw "No workspace under $WorkspaceRoot uses the target '$name'." } }
    $architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    foreach ($name in $found.Keys) {
        $images = @($found[$name].Values)
        $names = (@($images.Image | Sort-Object -Unique) -join "`n")
        $digest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($names))).Substring(0, 16).ToLowerInvariant()
        [pscustomobject]@{ Target = $name; Key = "rac-images-$name-$architecture-$digest"; Builds = @($images | Where-Object Runs).Count -gt 0; Images = $images }
    }
}

function Build-ToolchainImage {
    <#
    .SYNOPSIS
    Pulls or builds the toolchain images that the engine does not have yet, as rac does before a run, and returns them.
    .DESCRIPTION
    For each missing image, runs 'rac run --no-install -- true' with its version in a workspace that uses it: rac pulls or
    builds the image, then checks the tools of its target, so a broken image fails here. With Path, also writes every
    image of each target to <Path>/<target>.tar, for a cache that Import-ToolchainImage loads. Returns one object per
    target, with the seconds that each image took.
    .PARAMETER WorkspaceRoot
    Repository to search.
    .PARAMETER Target
    Targets to build, such as rust. Defaults to every target that a workspace uses.
    .PARAMETER Rac
    The rac that builds the images: an executable, or rac.dll, which runs with dotnet. Defaults to .rac/bin/rac.
    .PARAMETER Path
    Folder to write the archives to. It is created when it is missing.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Target,
        [string]$Rac,
        [string]$Path
    )
    $Rac = Resolve-RacCommand -WorkspaceRoot $WorkspaceRoot -Rac $Rac
    $engine = if ($Path) { Resolve-ContainerEngine -WorkspaceRoot $WorkspaceRoot }
    foreach ($group in Get-ToolchainImage -WorkspaceRoot $WorkspaceRoot -Target $Target -Rac $Rac) {
        $built = foreach ($image in $group.Images | Where-Object { -not $_.Present }) {
            if (-not $PSCmdlet.ShouldProcess($image.Image, "Pull or build with rac, as version $($image.Version) of $($image.Workspace)")) { continue }
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $run = Invoke-RacCommand $Rac @('run', '--no-install', '--workspace', $image.Workspace, '--target', $group.Target, '--version', $image.Version, '--', 'true')
            if ($run.ExitCode -ne 0) {
                throw "rac could not prepare $($image.Image), version $($image.Version) of $($image.Workspace): exit code $($run.ExitCode).`n" +
                    ((@($run.Output) + @($run.Error) | Select-Object -Last 30) -join "`n")
            }
            [pscustomobject]@{ Image = $image.Image; Seconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1) }
        }
        $archive = $null
        if ($Path) {
            $archive = [IO.Path]::Combine([IO.Path]::GetFullPath($Path, $WorkspaceRoot), "$($group.Target).tar")
            if ($PSCmdlet.ShouldProcess($archive, "Save $(@($group.Images).Count) images of $($group.Target)")) {
                New-Item -ItemType Directory -Force -Path (Split-Path $archive -Parent) | Out-Null
                # Podman writes one image per archive unless it is told otherwise. Docker takes several.
                $multiple = $engine -eq 'podman' ? @('--multi-image-archive') : @()
                Invoke-ContainerEngine $engine (@('save', '--output', $archive) + $multiple + @($group.Images.Image)) | Out-Null
            }
        }
        [pscustomobject]@{ Target = $group.Target; Key = $group.Key; Images = @($group.Images.Image); Built = @($built); Archive = $archive }
    }
}

function Import-ToolchainImage {
    <#
    .SYNOPSIS
    Loads the toolchain images of the archives in a folder into the container engine, and returns them.
    .DESCRIPTION
    Loads each .tar file of the folder, as Build-ToolchainImage writes them. rac then finds the images under their names
    and neither pulls nor builds them. Returns one object per archive, with the images that it held.
    .PARAMETER WorkspaceRoot
    Repository whose .container.yaml names the engine, unless RAC_ENGINE does.
    .PARAMETER Path
    Folder that holds the archives.
    .PARAMETER RemoveArchive
    Deletes each archive once it is loaded, which frees its space on the disk.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Path,
        [switch]$RemoveArchive
    )
    $folder = [IO.Path]::GetFullPath($Path, $WorkspaceRoot)
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { throw "No folder at $folder." }
    $engine = Resolve-ContainerEngine -WorkspaceRoot $WorkspaceRoot
    foreach ($archive in Get-ChildItem -LiteralPath $folder -Filter '*.tar' -File | Sort-Object Name) {
        if (-not $PSCmdlet.ShouldProcess($archive.FullName, "Load into $engine")) { continue }
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $output = Invoke-ContainerEngine $engine @('load', '--input', $archive.FullName)
        # Docker writes one "Loaded image: <name>" line per image, Podman one line that lists them.
        $images = @($output | ForEach-Object { if ("$_" -match 'Loaded image[^:]*:\s*(.+)$') { $Matches[1] -split ',\s*' } })
        if ($RemoveArchive) { Remove-Item -LiteralPath $archive.FullName }
        [pscustomobject]@{ Archive = $archive.Name; Images = $images; Seconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1) }
    }
}

Export-ModuleMember -Function 'Get-ToolchainImage', 'Build-ToolchainImage', 'Import-ToolchainImage'
