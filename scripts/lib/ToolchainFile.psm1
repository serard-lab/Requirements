#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Find-ToolchainFile {
    <#
    .SYNOPSIS
    Returns every rac.toolchain.json under a folder, without entering dependency, build or hidden folders.
    .DESCRIPTION
    Golden folders hold the expected output of rac scaffold. Their images come from the versions of the template packs,
    such as TypeScriptPack.Ts7, so they are left out unless IncludeGolden is given.
    .PARAMETER Path
    Folder to search, with its subfolders.
    .PARAMETER IncludeGolden
    Also searches the Golden folders, whose workspaces run in the same images as those that rac scaffold writes.
    #>
    [CmdletBinding()]
    [OutputType([string[]])]
    param(
        [Parameter(Mandatory)][string]$Path,
        [switch]$IncludeGolden
    )
    $skipped = if ($IncludeGolden) { '^(\..*|node_modules|bin|obj|vendor|target|dist)$' } else { '^(\..*|node_modules|bin|obj|vendor|target|dist|Golden)$' }
    foreach ($item in Get-ChildItem -LiteralPath $Path) {
        if (-not $item.PSIsContainer) { if ($item.Name -eq 'rac.toolchain.json') { $item.FullName } }
        elseif ($item.Name -notmatch $skipped -and -not ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Find-ToolchainFile -Path $item.FullName -IncludeGolden:$IncludeGolden
        }
    }
}

Export-ModuleMember -Function 'Find-ToolchainFile'
