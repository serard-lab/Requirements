#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Copy-SourceTree {
    <#
    .SYNOPSIS
    Copies source files to another folder, and replaces texts in them, such as namespaces.
    .DESCRIPTION
    Each file keeps its path below the source folder, unless a map renames it. The replacements apply in the order
    given, to every file, so a longer text that contains a shorter one must come first. The files are read and written
    as UTF-8, and a byte order mark is kept when the source had one. Returns one object per file, with the number of
    replacements made in it.
    .PARAMETER Source
    The folder to copy from.
    .PARAMETER Destination
    The folder to copy to. It is created when missing.
    .PARAMETER Include
    The paths to copy, relative to Source, with wildcards, such as src/*/*.cs. Defaults to every file.
    .PARAMETER Rename
    Maps a path relative to Source to another path relative to Destination. A file that the map does not name keeps
    its path.
    .PARAMETER Replace
    An ordered dictionary of texts and their replacements.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string]$Destination,
        [string[]]$Include = @('*'),
        [hashtable]$Rename = @{},
        [System.Collections.Specialized.OrderedDictionary]$Replace = [ordered]@{}
    )
    $root = (Resolve-Path -LiteralPath $Source).ProviderPath
    $files = Get-ChildItem -LiteralPath $root -File -Recurse | ForEach-Object {
        [pscustomobject]@{ File = $_; Relative = [IO.Path]::GetRelativePath($root, $_.FullName) -replace '\\', '/' }
    } | Where-Object { $relative = $_.Relative; @($Include | Where-Object { $relative -like $_ }).Count -gt 0 }
    if (-not @($files).Count) { throw "No file of $Source matches $($Include -join ', ')." }
    foreach ($entry in $files) {
        $bytes = [IO.File]::ReadAllBytes($entry.File.FullName)
        $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
        $text = [Text.UTF8Encoding]::new($false).GetString($bytes, $(if ($bom) { 3 } else { 0 }), $bytes.Length - $(if ($bom) { 3 } else { 0 }))
        $count = 0
        foreach ($old in $Replace.Keys) {
            $count += ([regex]::Matches($text, [regex]::Escape($old))).Count
            $text = $text.Replace([string]$old, [string]$Replace[$old])
        }
        $relative = if ($Rename.ContainsKey($entry.Relative)) { $Rename[$entry.Relative] } else { $entry.Relative }
        $target = [IO.Path]::Combine($Destination, $relative)
        if ($PSCmdlet.ShouldProcess($target, "Copy $($entry.Relative) with $count replacements")) {
            New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
            [IO.File]::WriteAllText($target, $text, [Text.UTF8Encoding]::new($bom))
        }
        [pscustomobject]@{ Source = $entry.Relative; Destination = $relative; Replacements = $count }
    }
}

Export-ModuleMember -Function 'Copy-SourceTree'
