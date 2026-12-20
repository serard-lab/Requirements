#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-GoldenWorkspace.psm1')) -ErrorAction Stop

# What a copy of an example leaves out: what its runs make again.
$script:generated = @('.rac', 'target', 'node_modules', 'vendor', '.venv', '__pycache__', '.pytest_cache', '.mypy_cache', '.ruff_cache')
# What .NET builds make again, next to a project file. Elsewhere, a bin folder is source, such as a Composer package's
# commands.
$script:dotnetGenerated = @('bin', 'obj')

function Test-GeneratedFolder {
    # Whether a run makes the folder again, so that a copy of the example can leave it out.
    param([IO.DirectoryInfo]$Folder)
    if ($Folder.Name -in $script:generated) { return $true }
    return $Folder.Name -in $script:dotnetGenerated -and
        @(Get-ChildItem -LiteralPath $Folder.Parent.FullName -File -Filter '*.*proj' -ErrorAction SilentlyContinue).Count -gt 0
}

function Read-Breakage {
    <#
    .SYNOPSIS
    Reads the breakages of an example from its breakage file.
    .DESCRIPTION
    The file is JSON: an array of objects with a Name, the File to change relative to the example, the Old text, which
    must appear exactly once in the file, the New text, and Expect, the qualified IDs of the criteria that must fail,
    such as BUILDER:AC-BUILD-002. An optional Prepare holds the arguments of a rac run on the copy, made after the
    change and again after it is undone, for what the tests cannot make on their read-only sources, such as the output
    of a code generator: ["--write", "packages", "--", "npm", "--version"].
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Path)
    $breakages = @(Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json)
    foreach ($breakage in $breakages) {
        foreach ($property in 'Name', 'File', 'Old', 'New', 'Expect') {
            if (-not $breakage.PSObject.Properties[$property]) { throw "A breakage of $Path has no $property." }
        }
        if (-not @($breakage.Expect).Count) { throw "The breakage $($breakage.Name) of $Path expects no criterion to fail." }
        if ($breakage.PSObject.Properties['Prepare'] -and -not @($breakage.Prepare).Count) {
            throw "The breakage $($breakage.Name) of $Path has an empty Prepare."
        }
    }
    $breakages
}

function Test-Breakage {
    <#
    .SYNOPSIS
    Breaks an example's product on purpose, once per breakage, and checks that the expected criteria catch each one.
    .DESCRIPTION
    Copies the example into .claude_tmp/breakages/<example>, without what its runs make again. For each breakage, it
    replaces the Old text of the File with the New one, runs rac test on the copy, reads the test reports, and puts the
    file back. A breakage with a Prepare runs it with rac run on the copy after the change, and again once the file is
    back. A breakage is caught when every expected criterion fails. The example itself is never changed. Returns
    one object per breakage, as each one ends, and throws when one is not caught.

    With a ThrottleLimit above 1, that many workers take the breakages from one queue, each with its own copy:
    <example>, then <example>.2, <example>.3 and so on. The objects then come in the order in which the breakages end.
    .PARAMETER Example
    The example's folder, such as examples/Builder/Builder.Rust.
    .PARAMETER Breakages
    The breakage file. Defaults to <example>.breakages.json next to the example's folder.
    .PARAMETER Name
    Wildcard pattern on the breakages' names. Defaults to every breakage.
    .PARAMETER ThrottleLimit
    How many breakages run at once. Defaults to 1. Each one holds a toolchain container, so the memory of the
    container engine bounds it.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Example,
        [string]$Breakages,
        [string]$Name = '*',
        [string]$Rac,
        [ValidateRange(1, 16)][int]$ThrottleLimit = 1
    )
    $source = (Resolve-Path -LiteralPath $Example).ProviderPath
    $label = Split-Path $source -Leaf
    if (-not $Breakages) { $Breakages = [IO.Path]::Combine((Split-Path $source -Parent), "$label.breakages.json") }
    $selected = @(Read-Breakage -Path $Breakages | Where-Object Name -like $Name)
    if (-not $selected.Count) { throw "No breakage of $Breakages matches '$Name'." }
    if (-not $Rac) {
        $windows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
        $Rac = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'bin', $(if ($windows) { 'rac.exe' } else { 'rac' }))
    }
    if (-not (Test-Path -LiteralPath $Rac -PathType Leaf)) { throw "rac not found at $Rac. Run scripts/Initialize-Rac.ps1 first." }
    $workers = [Math]::Min($ThrottleLimit, $selected.Count)
    $copy = [IO.Path]::Combine($WorkspaceRoot, '.claude_tmp', 'breakages', $label)
    $action = "Copy $label and test $($selected.Count) breakages$(if ($workers -gt 1) { ", $workers at a time" })"
    if (-not $PSCmdlet.ShouldProcess($copy, $action)) { return }

    # The copies of an earlier run go away, the numbered ones of its other workers too.
    $parent = Split-Path $copy -Parent
    if (Test-Path -LiteralPath $parent) {
        $earlier = "^$([regex]::Escape($label))(\.\d+)?$"
        Get-ChildItem -LiteralPath $parent -Directory | Where-Object Name -Match $earlier |
            ForEach-Object { Remove-Item -LiteralPath $_.FullName -Recurse -Force }
    }
    Copy-Example -Source $source -Destination $copy
    $copies = @($copy) + @(for ($worker = 2; $worker -le $workers; $worker++) {
        Copy-Item -LiteralPath $copy -Destination "$copy.$worker" -Recurse
        "$copy.$worker"
    })

    $queue = [Collections.Concurrent.ConcurrentQueue[object]]::new()
    foreach ($breakage in $selected) { $queue.Enqueue($breakage) }
    $module = $PSCommandPath
    $tests = if ($workers -eq 1) { { Invoke-BreakageQueue -Rac $Rac -Copy $copy -Queue $queue } }
    else {
        {
            # Each runspace imports this module and calls its worker in the module's scope, where it is defined.
            $copies | ForEach-Object -ThrottleLimit $workers -Parallel {
                $tested = Import-Module -Name $using:module -PassThru
                & $tested { param($Rac, $Copy, $Queue) Invoke-BreakageQueue -Rac $Rac -Copy $Copy -Queue $Queue } $using:Rac $_ $using:queue
            }
        }
    }
    $failures = [Collections.Generic.List[string]]::new()
    & $tests | ForEach-Object {
        if ($_.Reason) { $failures.Add("$($_.Breakage): $($_.Reason)") }
        [pscustomobject]@{
            Breakage = $_.Breakage
            Caught   = $_.Caught
            Expected = $_.Expected
            Failed   = $_.Failed
        }
    }
    if ($failures.Count) { throw "Breakages of $label that the criteria do not catch:`n$($failures -join "`n")" }
    # rac test exits with an error while a breakage fails its tests. That is the expected answer, not a failure.
    $global:LASTEXITCODE = 0
}

function Copy-Example {
    # Copies an example into a new folder, without what its runs make again.
    param([string]$Source, [string]$Destination)
    $null = New-Item -ItemType Directory -Path $Destination
    foreach ($item in Get-ChildItem -LiteralPath $Source -Force) {
        if ($item -is [IO.DirectoryInfo] -and (Test-GeneratedFolder -Folder $item)) { continue }
        Copy-Item -LiteralPath $item.FullName -Destination $Destination -Recurse -Force
    }
    # A nested folder that a run makes again, such as packages/x/node_modules, is left out too.
    Get-ChildItem -LiteralPath $Destination -Directory -Recurse -Force | Where-Object { Test-GeneratedFolder -Folder $_ } |
        Sort-Object { $_.FullName.Length } -Descending | ForEach-Object { if (Test-Path -LiteralPath $_.FullName) { Remove-Item -LiteralPath $_.FullName -Recurse -Force } }
}

function Invoke-BreakageQueue {
    # Tests the breakages of a queue one after another in one copy of the example, until the queue is empty. The
    # workers of a parallel run share the queue, so a slow breakage holds back only its own worker.
    param([string]$Rac, [string]$Copy, [Collections.Concurrent.ConcurrentQueue[object]]$Queue)
    $breakage = $null
    while ($Queue.TryDequeue([ref]$breakage)) { Invoke-Breakage -Rac $Rac -Copy $Copy -Breakage $breakage }
}

function Invoke-Breakage {
    # Tests one breakage in a copy of the example, and puts the copy back. Returns the breakage's result, whose Reason
    # says why it is not caught, or is null when it is.
    param([string]$Rac, [string]$Copy, $Breakage)
    $file = [IO.Path]::Combine($Copy, $Breakage.File)
    $original = [IO.File]::ReadAllText($file)
    $count = ([regex]::Matches($original, [regex]::Escape($Breakage.Old))).Count
    if ($count -ne 1) { throw "$($Breakage.Name): the old text appears $count times in $($Breakage.File), not once." }
    [IO.File]::WriteAllText($file, $original.Replace($Breakage.Old, $Breakage.New), [Text.UTF8Encoding]::new($false))
    $prepare = @(if ($Breakage.PSObject.Properties['Prepare']) { $Breakage.Prepare })
    try {
        if ($prepare.Count) { Invoke-BreakagePrepare -Rac $Rac -Copy $Copy -Arguments $prepare -Breakage $Breakage.Name }
        $results = [IO.Path]::Combine($Copy, '.rac', 'test-results')
        if (Test-Path -LiteralPath $results) { Remove-Item -LiteralPath $results -Recurse -Force }
        $run = @(& $Rac test --workspace $Copy 2>&1 | ForEach-Object { "$_" })
        $tests = @(if (Test-Path -LiteralPath $results) {
            Read-TestResult -Path $results -Index ([IO.Path]::Combine($Copy, 'rac.test-index.g.json'))
        })
        $failed = @($tests | Where-Object Failed | ForEach-Object Name | Sort-Object -Unique)
        $missed = @($Breakage.Expect | Where-Object { $_ -notin $failed })
        # A breakage that does not compile fails every test: that says nothing about the criteria.
        $compiles = $tests.Count -gt 0 -and $failed.Count -lt $tests.Count
        $reason = if (-not $compiles) { "every test failed or none ran, so the breakage may not compile:`n    $(($run | Select-Object -Last 20) -join "`n    ")" }
            elseif ($missed.Count) { "these criteria passed: $($missed -join ', ')" }
        [pscustomobject]@{
            Breakage = $Breakage.Name
            Caught   = -not $reason
            Expected = @($Breakage.Expect)
            Failed   = $failed
            Reason   = $reason
        }
    }
    finally {
        [IO.File]::WriteAllText($file, $original, [Text.UTF8Encoding]::new($false))
        # What the broken file made goes away before the next breakage.
        if ($prepare.Count) { Invoke-BreakagePrepare -Rac $Rac -Copy $Copy -Arguments $prepare -Breakage $Breakage.Name }
    }
}

function Invoke-BreakagePrepare {
    # Runs rac run with a breakage's Prepare arguments on the copy, and throws when it fails.
    param([string]$Rac, [string]$Copy, [string[]]$Arguments, [string]$Breakage)
    $run = @(& $Rac run --workspace $Copy @Arguments 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) {
        throw "$($Breakage): rac run $($Arguments -join ' ') failed:`n    $(($run | Select-Object -Last 20) -join "`n    ")"
    }
}

Export-ModuleMember -Function 'Read-Breakage', 'Test-Breakage'
