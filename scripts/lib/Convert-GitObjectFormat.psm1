#requires -Version 7.4
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Top-level entries of a git directory that the conversion rebuilds itself, and that are never copied from the
# original repository. Everything else (hooks, info/exclude, tool data such as gk/) is copied.
$script:RebuiltGitEntries = @(
    'objects', 'refs', 'logs', 'index', 'HEAD', 'config', 'packed-refs', 'shallow', 'worktrees', 'modules',
    'lost-found', 'ORIG_HEAD', 'FETCH_HEAD', 'MERGE_HEAD', 'MERGE_MSG', 'MERGE_MODE', 'CHERRY_PICK_HEAD',
    'REVERT_HEAD', 'BISECT_LOG', 'AUTO_MERGE', 'rebase-merge', 'rebase-apply', 'sequencer'
)

# Local configuration keys that git init writes for the new object format and that must not be copied.
$script:FormatConfigKeys = '^(core\.repositoryformatversion|core\.bare|core\.worktree|extensions\..*)$'

# Lines that start a signature inside an annotated tag message, which fast-export strips.
$script:TagSignatureMarkers = @(
    '-----BEGIN PGP SIGNATURE-----', '-----BEGIN PGP MESSAGE-----', '-----BEGIN SSH SIGNATURE-----',
    '-----BEGIN SIGNED MESSAGE-----'
)

function New-GitStartInfo {
    param([string]$Repository, [Parameter(Mandatory)][string[]]$Arguments, [switch]$RedirectInput)
    $info = [Diagnostics.ProcessStartInfo]::new('git')
    if ($Repository) { $info.ArgumentList.Add('-C'); $info.ArgumentList.Add($Repository) }
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.RedirectStandardInput = [bool]$RedirectInput
    $utf8 = [Text.UTF8Encoding]::new($false)
    $info.StandardOutputEncoding = $utf8
    $info.StandardErrorEncoding = $utf8
    $info
}

function Invoke-GitCommand {
    <#
    .SYNOPSIS
    Runs git and returns its exit code, standard output and standard error. Throws on a non-zero exit code unless
    -AllowFailure is given.
    #>
    param([string]$Repository, [Parameter(Mandatory)][string[]]$Arguments, [switch]$AllowFailure)
    $process = [Diagnostics.Process]::Start((New-GitStartInfo -Repository $Repository -Arguments $Arguments))
    try {
        $errorTask = $process.StandardError.ReadToEndAsync()
        $output = $process.StandardOutput.ReadToEnd()
        $process.WaitForExit()
        $errorText = $errorTask.GetAwaiter().GetResult()
        $exitCode = $process.ExitCode
    }
    finally { $process.Dispose() }
    $result = [pscustomobject]@{ ExitCode = $exitCode; Output = $output; Error = $errorText.Trim() }
    if ($result.ExitCode -ne 0 -and -not $AllowFailure) {
        throw "git $($Arguments -join ' ') failed with exit code $($result.ExitCode): $($result.Error)"
    }
    $result
}

function Get-GitLines {
    param([string]$Repository, [Parameter(Mandatory)][string[]]$Arguments)
    @((Invoke-GitCommand -Repository $Repository -Arguments $Arguments).Output -split "`n" | Where-Object { $_ -ne '' })
}

function Copy-GitFastExport {
    <#
    .SYNOPSIS
    Streams git fast-export from one repository into git fast-import in another, byte for byte, and returns the
    warnings both printed.
    #>
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string[]]$ExportArguments,
        [Parameter(Mandatory)][string]$Target
    )
    $export = [Diagnostics.Process]::Start((New-GitStartInfo -Repository $Source -Arguments (@('fast-export') + $ExportArguments)))
    try {
        $import = [Diagnostics.Process]::Start((New-GitStartInfo -Repository $Target -Arguments @('fast-import', '--quiet') -RedirectInput))
    }
    catch { $export.Kill(); $export.Dispose(); throw }
    try {
        $exportError = $export.StandardError.ReadToEndAsync()
        $importError = $import.StandardError.ReadToEndAsync()
        $importOutput = $import.StandardOutput.ReadToEndAsync()
        $copyFailure = $null
        try { $export.StandardOutput.BaseStream.CopyTo($import.StandardInput.BaseStream) }
        catch { $copyFailure = $_.Exception.Message }
        finally { try { $import.StandardInput.Close() } catch { } }
        $import.WaitForExit()
        # fast-export blocks on a full pipe when fast-import stopped early.
        if (-not $export.WaitForExit(10000)) { $export.Kill(); $export.WaitForExit() }
        $exportText = $exportError.GetAwaiter().GetResult().Trim()
        $importText = (($importError.GetAwaiter().GetResult(), $importOutput.GetAwaiter().GetResult()) -join "`n").Trim()
        if ($export.ExitCode -ne 0) { throw "git fast-export failed with exit code $($export.ExitCode): $exportText" }
        if ($import.ExitCode -ne 0) { throw "git fast-import failed with exit code $($import.ExitCode): $importText" }
        if ($copyFailure) { throw "The fast-export stream could not be copied: $copyFailure" }
        @($exportText, $importText | Where-Object { $_ })
    }
    finally { $export.Dispose(); $import.Dispose() }
}

function Read-GitObjectStore {
    <#
    .SYNOPSIS
    Reads every object of a repository into a dictionary from object id to its type and content.
    .DESCRIPTION
    Holds the whole repository in memory, so it suits repositories of a few hundred megabytes at most.
    #>
    param([Parameter(Mandatory)][string]$Repository)
    $process = [Diagnostics.Process]::Start((New-GitStartInfo -Repository $Repository -Arguments @('cat-file', '--batch-all-objects', '--batch', '--unordered')))
    $store = [Collections.Generic.Dictionary[string, object]]::new([StringComparer]::Ordinal)
    try {
        $errorTask = $process.StandardError.ReadToEndAsync()
        $stream = [IO.BufferedStream]::new($process.StandardOutput.BaseStream, 1MB)
        $line = [IO.MemoryStream]::new()
        while ($true) {
            $line.SetLength(0)
            $byte = $stream.ReadByte()
            while ($byte -ne -1 -and $byte -ne 10) { $line.WriteByte([byte]$byte); $byte = $stream.ReadByte() }
            if ($byte -eq -1) {
                if ($line.Length) { throw 'git cat-file ended in the middle of an object header.' }
                break
            }
            $header = [Text.Encoding]::ASCII.GetString($line.ToArray()) -split ' '
            if ($header.Count -ne 3) { throw "Unexpected git cat-file header: $($header -join ' ')" }
            $content = [byte[]]::new([int]$header[2])
            $stream.ReadExactly($content, 0, $content.Length)
            if ($stream.ReadByte() -ne 10) { throw "git cat-file output is malformed after object $($header[0])." }
            $store[$header[0]] = [pscustomobject]@{ Type = $header[1]; Content = $content }
        }
        $process.WaitForExit()
        $errorText = $errorTask.GetAwaiter().GetResult().Trim()
        if ($process.ExitCode -ne 0) { throw "git cat-file failed with exit code $($process.ExitCode): $errorText" }
    }
    finally { $process.Dispose() }
    $store
}

function Get-GitObjectId {
    <#
    .SYNOPSIS
    Computes the id git gives an object of this type and content in the sha1 or sha256 object format.
    #>
    param(
        [Parameter(Mandatory)][string]$Type,
        [Parameter(Mandatory)][AllowEmptyCollection()][byte[]]$Content,
        [Parameter(Mandatory)][ValidateSet('sha1', 'sha256')][string]$ObjectFormat
    )
    $header = [Text.Encoding]::ASCII.GetBytes("$Type $($Content.Length)`0")
    $buffer = [byte[]]::new($header.Length + $Content.Length)
    [Array]::Copy($header, $buffer, $header.Length)
    [Array]::Copy($Content, 0, $buffer, $header.Length, $Content.Length)
    $hash = if ($ObjectFormat -eq 'sha256') { [Security.Cryptography.SHA256]::HashData($buffer) } else { [Security.Cryptography.SHA1]::HashData($buffer) }
    [Convert]::ToHexString($hash).ToLowerInvariant()
}

function ConvertTo-TranslatedTree {
    param([Parameter(Mandatory)][hashtable]$Context, [Parameter(Mandatory)][AllowEmptyCollection()][byte[]]$Content)
    $output = [IO.MemoryStream]::new()
    $idLength = $Context.SourceIdLength
    $position = 0
    while ($position -lt $Content.Length) {
        $space = [Array]::IndexOf($Content, [byte]32, $position)
        $nul = if ($space -ge 0) { [Array]::IndexOf($Content, [byte]0, $space) } else { -1 }
        if ($nul -lt 0 -or $nul + 1 + $idLength -gt $Content.Length) { throw 'A tree object is malformed.' }
        $mode = [Text.Encoding]::ASCII.GetString($Content, $position, $space - $position)
        if ($mode -eq '160000') { throw 'The repository has submodules, whose commits cannot be converted to another object format.' }
        $child = [Convert]::ToHexString($Content, $nul + 1, $idLength).ToLowerInvariant()
        $translated = [Convert]::FromHexString((Get-TranslatedObjectId -Context $Context -Id $child))
        $output.Write($Content, $position, $nul + 1 - $position)
        $output.Write($translated, 0, $translated.Length)
        $position = $nul + 1 + $idLength
    }
    , $output.ToArray()
}

function ConvertTo-TranslatedHeaderObject {
    <#
    .SYNOPSIS
    Translates a commit or an annotated tag the way fast-export and fast-import rewrite it: ids in the target format,
    signatures and extra headers dropped, the message kept byte for byte.
    #>
    param(
        [Parameter(Mandatory)][hashtable]$Context,
        [Parameter(Mandatory)][ValidateSet('commit', 'tag')][string]$Type,
        [Parameter(Mandatory)][AllowEmptyCollection()][byte[]]$Content
    )
    # Latin-1 maps every byte to one character, so any message encoding survives the round trip.
    $latin1 = [Text.Encoding]::Latin1
    $text = $latin1.GetString($Content)
    $split = $text.IndexOf("`n`n")
    if ($split -ge 0) { $headerText = $text.Substring(0, $split); $body = $text.Substring($split + 2) }
    else { $headerText = $text.TrimEnd("`n"); $body = '' }

    $fields = [Collections.Generic.List[string]]::new()
    foreach ($line in $headerText -split "`n") {
        if ($line.StartsWith(' ') -and $fields.Count) { $fields[$fields.Count - 1] += "`n$line" } else { $fields.Add($line) }
    }
    $kept = foreach ($field in $fields) {
        $name, $value = $field -split ' ', 2
        switch ($name) {
            { $_ -in 'tree', 'parent', 'object' } { "$name $(Get-TranslatedObjectId -Context $Context -Id $value)"; break }
            { $_ -in 'author', 'committer', 'encoding', 'type', 'tag', 'tagger' } { $field; break }
            { $_ -in 'gpgsig', 'gpgsig-sha256' } { $Context.DroppedSignatures++; break }
            default { $Context.DroppedHeaders++ }
        }
    }
    if ($Type -eq 'tag') {
        $signature = -1
        foreach ($marker in $script:TagSignatureMarkers) {
            $index = if ($body.StartsWith($marker)) { 0 } else { $body.IndexOf("`n$marker") }
            if ($index -ge 0 -and -not $body.StartsWith($marker)) { $index++ }
            if ($index -ge 0 -and ($signature -lt 0 -or $index -lt $signature)) { $signature = $index }
        }
        if ($signature -ge 0) { $body = $body.Substring(0, $signature); $Context.DroppedSignatures++ }
    }
    , $latin1.GetBytes((($kept -join "`n") + "`n`n" + $body))
}

function Get-TranslatedObjectId {
    <#
    .SYNOPSIS
    Returns the id that an object of the source repository has once converted to the target object format.
    .DESCRIPTION
    Trees and tags are translated recursively. Commits should be translated parents first, which the caller ensures
    with git rev-list --topo-order --reverse, so that a long history does not recurse deeply.
    #>
    param([Parameter(Mandatory)][hashtable]$Context, [Parameter(Mandatory)][string]$Id)
    $translated = $null
    if ($Context.Translated.TryGetValue($Id, [ref]$translated)) { return $translated }
    $object = $null
    if (-not $Context.Store.TryGetValue($Id, [ref]$object)) { throw "Object $Id is missing from the source repository." }
    if ($object.Type -eq 'blob') { $content = $object.Content }
    elseif ($object.Type -eq 'tree') { $content = ConvertTo-TranslatedTree -Context $Context -Content $object.Content }
    elseif ($object.Type -in 'commit', 'tag') { $content = ConvertTo-TranslatedHeaderObject -Context $Context -Type $object.Type -Content $object.Content }
    else { throw "Object $Id has the unknown type $($object.Type)." }
    $translated = Get-GitObjectId -Type $object.Type -Content $content -ObjectFormat $Context.TargetFormat
    $Context.Translated[$Id] = $translated
    $translated
}

function Get-GitRefs {
    param([Parameter(Mandatory)][string]$Repository)
    foreach ($line in Get-GitLines -Repository $Repository -Arguments @('for-each-ref', '--format=%(objectname) %(objecttype) %(*objecttype) %(refname)')) {
        $id, $type, $peeled, $name = $line -split ' ', 4
        [pscustomobject]@{ Name = $name; Id = $id; Type = $type; PeeledType = $peeled }
    }
}

function Copy-GitLocalState {
    <#
    .SYNOPSIS
    Copies the local configuration (remotes, upstreams and the rest) and the files that are not objects or refs, such
    as hooks and info/exclude, from one git directory to another.
    #>
    param([Parameter(Mandatory)][string]$SourceGitDir, [Parameter(Mandatory)][string]$TargetGitDir)
    $entries = (Invoke-GitCommand -Arguments @('config', '--file', (Join-Path $SourceGitDir 'config'), '--list', '-z')).Output -split "`0" | Where-Object { $_ }
    $pairs = foreach ($entry in $entries) {
        $key, $value = $entry -split "`n", 2
        if ($key -notmatch $script:FormatConfigKeys) { [pscustomobject]@{ Key = $key; Value = $value } }
    }
    $targetConfig = Join-Path $TargetGitDir 'config'
    foreach ($key in @($pairs | ForEach-Object Key | Select-Object -Unique)) {
        $null = Invoke-GitCommand -Arguments @('config', '--file', $targetConfig, '--unset-all', $key) -AllowFailure
    }
    foreach ($pair in $pairs) {
        $arguments = @('config', '--file', $targetConfig, '--add', $pair.Key)
        if ($null -ne $pair.Value) { $arguments += $pair.Value }
        $null = Invoke-GitCommand -Arguments $arguments
    }
    foreach ($item in Get-ChildItem -LiteralPath $SourceGitDir -Force) {
        if ($item.Name -in $script:RebuiltGitEntries -or $item.Name -like '*.lock') { continue }
        $destination = Join-Path $TargetGitDir $item.Name
        if (Test-Path -LiteralPath $destination) { Remove-Item -LiteralPath $destination -Recurse -Force }
        Copy-Item -LiteralPath $item.FullName -Destination $destination -Recurse -Force
    }
}

function Convert-GitObjectFormat {
    <#
    .SYNOPSIS
    Rebuilds a repository in another object format (sha1 or sha256), checks the result and can swap it in.
    .DESCRIPTION
    Git cannot change the object format of a repository in place, and cannot push to a remote of the other format.
    This function creates an empty repository in the target format under StagingPath and streams every branch and tag
    into it with git fast-export and git fast-import. Every commit and tag gets a new id. Commit and tag signatures are
    dropped, because they sign the old ids. Refs that point to a tree or a blob, such as tool checkpoints, cannot be
    exported: they are skipped and listed in SkippedRefs. Reflogs and stashes are not kept.

    The result is then checked independently: every object of the original repository is read, its id in the target
    format is recomputed, and each converted ref must point to exactly that id. git fsck must also pass.

    With -Swap, the local configuration (remotes included), hooks and other files of the git directory are copied into
    the new repository, the original .git is moved to StagingPath\original.git as a backup and the new one takes its
    place. The index is rebuilt and the working tree must then show no change, otherwise everything is moved back.
    -Swap needs a clean working tree and no merge, rebase or other operation in progress.
    .PARAMETER WorkspaceRoot
    The repository to convert. Its git directory must be WorkspaceRoot\.git, without linked worktrees or submodules.
    .PARAMETER ObjectFormat
    The target object format.
    .PARAMETER StagingPath
    An empty or missing folder that receives the new repository (in repo\) and, with -Swap, the backup.
    .PARAMETER Swap
    Replaces the repository's .git with the converted one once it is checked.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('sha1', 'sha256')][string]$ObjectFormat = 'sha256',
        [Parameter(Mandatory)][string]$StagingPath,
        [switch]$Swap
    )
    $root = [IO.Path]::GetFullPath($WorkspaceRoot)
    $gitDir = [IO.Path]::GetFullPath(@(Get-GitLines -Repository $root -Arguments @('rev-parse', '--absolute-git-dir'))[0])
    $expectedGitDir = Join-Path $root '.git'
    if ($gitDir -ne $expectedGitDir -or -not (Test-Path -LiteralPath $gitDir -PathType Container)) {
        throw "The git directory of $root is $gitDir. Only a repository whose git directory is $expectedGitDir can be converted."
    }
    $sourceFormat = @(Get-GitLines -Repository $root -Arguments @('rev-parse', '--show-object-format'))[0]
    if ($sourceFormat -eq $ObjectFormat) { throw "$root already uses the $ObjectFormat object format." }
    if (@(Get-GitLines -Repository $root -Arguments @('worktree', 'list', '--porcelain') | Where-Object { $_ -like 'worktree *' }).Count -gt 1) {
        throw "$root has linked worktrees. Remove them with git worktree remove first."
    }
    if ($Swap) {
        $busy = @('MERGE_HEAD', 'CHERRY_PICK_HEAD', 'REVERT_HEAD', 'BISECT_LOG', 'rebase-merge', 'rebase-apply', 'sequencer' |
            Where-Object { Test-Path -LiteralPath (Join-Path $gitDir $_) })
        if ($busy) { throw "A git operation is in progress in $root ($($busy -join ', ')). Finish or abort it first." }
        $changes = (Invoke-GitCommand -Repository $root -Arguments @('status', '--porcelain', '--untracked-files=no')).Output.Trim()
        if ($changes) { throw "The working tree of $root has uncommitted changes. Commit or stash them first:`n$changes" }
    }

    $refs = @(Get-GitRefs -Repository $root)
    $exported = @($refs | Where-Object { $_.Type -eq 'commit' -or ($_.Type -eq 'tag' -and $_.PeeledType -eq 'commit') })
    $skipped = @($refs | Where-Object { $_ -notin $exported })
    if (-not $exported) { throw "$root has no branch or tag to convert." }
    $head = (Invoke-GitCommand -Repository $root -Arguments @('symbolic-ref', '-q', 'HEAD') -AllowFailure).Output.Trim()
    $detachedHead = if ($head) { $null } else { @(Get-GitLines -Repository $root -Arguments @('rev-parse', 'HEAD'))[0] }
    if ($head -and $head -notin $exported.Name) { throw "HEAD points to $head, which is not a branch that can be converted." }

    $staging = [IO.Path]::GetFullPath($StagingPath)
    if ((Test-Path -LiteralPath $staging) -and @(Get-ChildItem -LiteralPath $staging -Force).Count) { throw "$staging is not empty." }
    $newRoot = Join-Path $staging 'repo'
    $newGitDir = Join-Path $newRoot '.git'
    $backup = Join-Path $staging 'original.git'
    $result = [pscustomobject]@{
        WorkspaceRoot = $root; SourceFormat = $sourceFormat; ObjectFormat = $ObjectFormat; StagingRepository = $newRoot
        Refs = @(); SkippedRefs = @($skipped | ForEach-Object Name); DroppedSignatures = 0; DroppedHeaders = 0
        Warnings = @(); Swapped = $false; Backup = $null
    }
    if (-not $PSCmdlet.ShouldProcess($newRoot, "Create a $ObjectFormat copy of $root with $($exported.Count) refs")) { return $result }

    $null = New-Item -ItemType Directory -Path $staging -Force
    $null = Invoke-GitCommand -Arguments @('init', '--quiet', "--object-format=$ObjectFormat", $newRoot)
    $exportArguments = @('--signed-tags=strip', '--signed-commits=strip', '--reencode=no', '--use-done-feature') + @($exported.Name)
    $result.Warnings = @(Copy-GitFastExport -Source $root -ExportArguments $exportArguments -Target $newRoot)

    $context = @{
        Store = Read-GitObjectStore -Repository $root
        Translated = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
        SourceIdLength = if ($sourceFormat -eq 'sha256') { 32 } else { 20 }
        TargetFormat = $ObjectFormat; DroppedSignatures = 0; DroppedHeaders = 0
    }
    foreach ($commit in Get-GitLines -Repository $root -Arguments (@('rev-list', '--topo-order', '--reverse') + @($exported.Name))) {
        $null = Get-TranslatedObjectId -Context $context -Id $commit
    }
    $newRefs = @{}
    foreach ($ref in Get-GitRefs -Repository $newRoot) { $newRefs[$ref.Name] = $ref.Id }
    $mismatches = @()
    $result.Refs = @(foreach ($ref in $exported) {
        $expected = Get-TranslatedObjectId -Context $context -Id $ref.Id
        $actual = $newRefs[$ref.Name]
        if ($actual -ne $expected) { $mismatches += "$($ref.Name): expected $expected, found $(if ($actual) { $actual } else { 'nothing' })" }
        [pscustomobject]@{ Name = $ref.Name; OldId = $ref.Id; NewId = $actual }
    })
    $extra = @($newRefs.Keys | Where-Object { $_ -notin $exported.Name })
    if ($extra) { $mismatches += "unexpected refs: $($extra -join ', ')" }
    if ($mismatches) { throw "The converted repository in $newRoot differs from the original:`n$($mismatches -join "`n")" }
    $result.DroppedSignatures = $context.DroppedSignatures
    $result.DroppedHeaders = $context.DroppedHeaders
    $null = Invoke-GitCommand -Repository $newRoot -Arguments @('fsck', '--no-progress', '--no-dangling')

    if ($head) { $null = Invoke-GitCommand -Repository $newRoot -Arguments @('symbolic-ref', 'HEAD', $head) }
    else { $null = Invoke-GitCommand -Repository $newRoot -Arguments @('update-ref', '--no-deref', 'HEAD', $context.Translated[$detachedHead]) }

    if (-not $Swap) { return $result }
    if (-not $PSCmdlet.ShouldProcess($gitDir, "Replace with the $ObjectFormat repository, keeping the original in $backup")) { return $result }
    Copy-GitLocalState -SourceGitDir $gitDir -TargetGitDir $newGitDir
    $movedOut = $false
    $movedIn = $false
    try {
        Move-Item -LiteralPath $gitDir -Destination $backup
        $movedOut = $true
        Move-Item -LiteralPath $newGitDir -Destination $gitDir
        $movedIn = $true
        $null = Invoke-GitCommand -Repository $root -Arguments @('reset', '--quiet')
        $changes = (Invoke-GitCommand -Repository $root -Arguments @('status', '--porcelain', '--untracked-files=no')).Output.Trim()
        if ($changes) { throw "After the swap the working tree differs from HEAD:`n$changes" }
    }
    catch {
        $failure = $_
        if ($movedIn) { Move-Item -LiteralPath $gitDir -Destination $newGitDir }
        if ($movedOut) { Move-Item -LiteralPath $backup -Destination $gitDir }
        throw "The swap was undone, $gitDir is the original again. Close programs that hold files of .git open, such as editors, if it could not be moved. $failure"
    }
    $result.Swapped = $true
    $result.Backup = $backup
    $result
}

Export-ModuleMember -Function 'Convert-GitObjectFormat'
