#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Clear-ClaudeTemp {
    <#
    .SYNOPSIS
    Deletes everything in the workspace's .claude_tmp folder, and keeps the folder.
    .DESCRIPTION
    .claude_tmp holds temporary files: scratch scripts, logs, test output (AGENTS.md). Each deletion goes through
    ShouldProcess, so -WhatIf and -Confirm apply. Returns one object per file or folder, whose Deleted is false when
    ShouldProcess declined it. A file or folder changed more recently than -OlderThan stays, so that
    a command still writing its log is not disturbed. Throws when a file cannot be deleted, after trying the others.
    .PARAMETER WorkspaceRoot
    The repository, whose .claude_tmp is emptied.
    .PARAMETER OlderThan
    Deletes only what was last changed at least this long ago. Zero, the default, deletes everything.
    .PARAMETER Name
    Optional exact names of entries directly under .claude_tmp.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [TimeSpan]$OlderThan = [TimeSpan]::Zero,
        [ValidateNotNullOrEmpty()][string[]]$Name
    )
    $root = [IO.Path]::GetFullPath($WorkspaceRoot)
    $folder = [IO.Path]::Combine($root, '.claude_tmp')
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { return }
    # A link would lead the deletion outside the workspace.
    if ((Get-Item -LiteralPath $folder -Force).LinkType) { throw "$folder is a link. Delete what it points to yourself." }
    $before = [DateTime]::UtcNow - $OlderThan
    $failures = @()
    foreach ($item in Get-ChildItem -LiteralPath $folder -Force) {
        if ($Name -and $item.Name -cnotin $Name) { continue }
        $changed = if ($item.PSIsContainer -and -not $item.LinkType) {
            @(Get-ChildItem -LiteralPath $item.FullName -Recurse -Force -File | ForEach-Object LastWriteTimeUtc) + $item.LastWriteTimeUtc | Sort-Object | Select-Object -Last 1
        } else { $item.LastWriteTimeUtc }
        if ($changed -gt $before) { continue }
        $size = if ($item.PSIsContainer) {
            # Empty profiles and test layout folders can contain no files at all.
            $measure = Get-ChildItem -LiteralPath $item.FullName -Recurse -Force -File | Measure-Object Length -Sum
            if ($measure) { $measure.Sum } else { 0 }
        } else { $item.Length }
        $deleted = $PSCmdlet.ShouldProcess($item.FullName, 'Delete')
        if ($deleted) {
            try {
                # A link is deleted itself, never what it points to.
                if ($item.LinkType) { $item.Delete() } else { Remove-Item -LiteralPath $item.FullName -Recurse -Force }
            }
            catch {
                $failures += "$($item.FullName): $($_.Exception.Message)"
                continue
            }
        }
        [pscustomobject]@{ Path = $item.FullName; Folder = $item.PSIsContainer; Bytes = [long]$size; Changed = $changed; Deleted = $deleted }
    }
    if ($failures.Count) { throw "Some files of .claude_tmp could not be deleted, such as files still open:`n$($failures -join "`n")" }
}

Export-ModuleMember -Function 'Clear-ClaudeTemp'
