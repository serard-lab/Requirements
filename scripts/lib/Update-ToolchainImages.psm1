#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerRegistry.psm1') -ErrorAction Stop

function Find-ToolchainFile {
    <#
    .SYNOPSIS
    Returns every rac.toolchain.json under a folder, without entering dependency, build or hidden folders.
    Golden folders hold the expected output of rac scaffold. Their images come from the versions of the template packs, such as TypeScriptPack.Ts7.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param([Parameter(Mandatory)][string]$Path)
    foreach ($item in Get-ChildItem -LiteralPath $Path) {
        if (-not $item.PSIsContainer) { if ($item.Name -eq 'rac.toolchain.json') { $item.FullName } }
        elseif ($item.Name -notmatch '^(\..*|node_modules|bin|obj|vendor|target|dist|Golden)$' -and -not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Find-ToolchainFile $item.FullName
        }
    }
}

function Get-ToolchainVersion {
    <#
    .SYNOPSIS
    Returns the versions of a parsed rac.toolchain.json, from the workspace itself and from its targets.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)]$Toolchain)
    # Windows PowerShell skips 'ForEach-Object Value' under -WhatIf, so the values are read in plain loops.
    $layers = @($Toolchain)
    if ($Toolchain.PSObject.Properties['targets']) { $layers += @(foreach ($target in $Toolchain.targets.PSObject.Properties) { $target.Value }) }
    foreach ($layer in $layers) {
        if ($layer.PSObject.Properties['versions']) { foreach ($version in $layer.versions.PSObject.Properties) { $version.Value } }
    }
}

function Set-ImageDigest {
    <#
    .SYNOPSIS
    Returns a text with the digest of each image replaced, and keeps everything else as it is.
    .PARAMETER Text
    Content of a rac.toolchain.json or a Containerfile.
    .PARAMETER Digest
    New digest for each image name.
    .PARAMETER Containerfile
    The text is a Containerfile.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)][string]$Text, [Parameter(Mandatory)][hashtable]$Digest, [switch]$Containerfile)
    if ($Containerfile) {
        return [regex]::Replace($Text, $script:containerImage, { param($m) "$($m.Groups['image'].Value)@$($Digest[$m.Groups['image'].Value])" }.GetNewClosure())
    }
    return [regex]::Replace($Text, '(?<lead>\s*)"image"\s*:\s*"(?<image>[^"]+)"(?:(?<gap>\s*,\s*)"digest"\s*:\s*"[^"]*")?', {
            param($m)
            $lead = $m.Groups['lead'].Value
            # A new digest goes on its own line when the image has one.
            $gap = if ($m.Groups['gap'].Success) { $m.Groups['gap'].Value } elseif ($lead.Contains("`n")) { ",$lead" } else { ', ' }
            $image = $m.Groups['image'].Value
            "$lead`"image`": `"$image`"$gap`"digest`": `"$($Digest[$image])`""
        }.GetNewClosure())
}

$script:containerImage = '(?im)(?<=^\s*FROM\s+(?:--platform=\S+\s+)?|--from=)(?<image>[^\s@]+:[^\s@:/]+)(?:@(?<digest>sha256:[0-9a-f]{64}))?'

function Update-ToolchainImage {
    <#
    .SYNOPSIS
    Writes the current digest of every image in the toolchain files of a workspace, and returns one object for each image.
    .PARAMETER Workspace
    Folder to search, with its subfolders.
    .PARAMETER ListNew
    Also return newer tags of the same form.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param([Parameter(Mandatory)][string]$Workspace, [switch]$ListNew)
    $root = (Get-Item -LiteralPath $Workspace -Force).FullName
    $files = [ordered]@{}
    foreach ($path in Find-ToolchainFile $root) {
        $versions = @(Get-ToolchainVersion ([IO.File]::ReadAllText($path) | ConvertFrom-Json))
        $files[$path] = @($versions | Where-Object { $_.PSObject.Properties['image'] } | ForEach-Object {
                [pscustomobject]@{ Image = $_.image; Digest = if ($_.PSObject.Properties['digest']) { $_.digest } }
            })
        foreach ($version in $versions | Where-Object { $_.PSObject.Properties['build'] }) {
            $build = [IO.Path]::GetFullPath([IO.Path]::Combine((Split-Path $path -Parent), $version.build))
            $files[$build] = @([regex]::Matches([IO.File]::ReadAllText($build), $script:containerImage) | ForEach-Object {
                    [pscustomobject]@{ Image = $_.Groups['image'].Value; Digest = if ($_.Groups['digest'].Success) { $_.Groups['digest'].Value } }
                })
        }
    }
    if (-not $files.Count) { throw "No rac.toolchain.json under $root." }

    # Ask every registry before writing anything, so a failure leaves no file half updated.
    $digests = @{}
    $newer = @{}
    foreach ($image in $files.Values | ForEach-Object { $_ } | ForEach-Object { $_.Image } | Select-Object -Unique) {
        $digests[$image] = Get-ImageDigest $image
        if ($ListNew) { $newer[$image] = @(Get-NewerImageTag $image) }
    }
    foreach ($path in $files.Keys) {
        $old = [IO.File]::ReadAllText($path)
        $isJson = $path -like '*.json'
        $new = Set-ImageDigest -Text $old -Digest $digests -Containerfile:(-not $isJson)
        # A digest anywhere else would now be there twice, and JSON readers disagree about which one counts.
        if ($isJson -and [regex]::Matches($new, '"digest"\s*:').Count -ne [regex]::Matches($new, '"image"\s*:').Count) {
            throw "${path}: put each 'digest' right after its 'image'."
        }
        if ($new -ne $old -and $PSCmdlet.ShouldProcess($path, 'Write the current image digests')) {
            [IO.File]::WriteAllText($path, $new, [Text.UTF8Encoding]::new($false))
        }
        foreach ($entry in $files[$path] | Sort-Object Image -Unique) {
            $row = [ordered]@{
                File = $path.Substring($root.Length).TrimStart('\', '/'); Image = $entry.Image
                Changed = $entry.Digest -ne $digests[$entry.Image]; OldDigest = $entry.Digest; NewDigest = $digests[$entry.Image]
            }
            if ($ListNew) { $row.NewerTags = $newer[$entry.Image] }
            [pscustomobject]$row
        }
    }
}

Export-ModuleMember -Function 'Update-ToolchainImage'
