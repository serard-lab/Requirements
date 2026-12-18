#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-GoldenWorkspace.psm1')) -ErrorAction Stop

function Find-Example {
    <#
    .SYNOPSIS
    Returns the folders of examples/ that rac test runs, those with a rac.toolchain.json.
    .PARAMETER Name
    Wildcard pattern on the folder's name, such as Result.*. Defaults to every example.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Name = '*'
    )
    $examples = [IO.Path]::Combine($WorkspaceRoot, 'examples')
    Get-ChildItem -LiteralPath $examples -Directory | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Directory } |
        Where-Object { $_.Name -like $Name -and (Test-Path -LiteralPath ([IO.Path]::Combine($_.FullName, 'rac.toolchain.json'))) } |
        ForEach-Object FullName | Sort-Object
}

function Test-Example {
    <#
    .SYNOPSIS
    Runs rac test and the linters of its language on each example, and checks that both pass.
    .DESCRIPTION
    An example is a workspace written by rac scaffold, whose product and tests someone wrote. Every acceptance test must
    pass, and the linters must accept the files, as for a golden workspace. The examples run in place: rac test writes
    only in their .rac folder. A product that an example uses comes from the repository's Registries, so publish it first
    with rac publish. Returns one object per example, and throws when one of them fails.
    .PARAMETER Name
    Wildcard pattern on the example's folder name, such as Builder.*. Defaults to every example.
    .PARAMETER Path
    Workspaces to check instead of those of examples/.
    .PARAMETER Publish
    Publishes each example that passes with rac publish, so that the examples tested after it can use its products. Run
    Result before Builder.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Name = '*',
        [string[]]$Path,
        [string]$Rac,
        [switch]$Publish
    )
    if (-not $Rac) {
        $windows = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
        $Rac = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'bin', $(if ($windows) { 'rac.exe' } else { 'rac' }))
    }
    if (-not (Test-Path -LiteralPath $Rac -PathType Leaf)) { throw "rac not found at $Rac. Run scripts/Initialize-Rac.ps1 first." }
    $workspaces = @(if ($Path) { $Path | ForEach-Object { (Resolve-Path -LiteralPath $_).ProviderPath } }
        else { Find-Example -WorkspaceRoot $WorkspaceRoot -Name $Name })
    if (-not $workspaces.Count) { throw "No example matches '$Name'." }
    $failures = @()
    foreach ($workspace in $workspaces) {
        $label = $(if ($workspace.StartsWith($WorkspaceRoot)) { $workspace.Substring($WorkspaceRoot.Length).TrimStart('\', '/') } else { $workspace }) -replace '\\', '/'
        $toolchain = Get-Content -LiteralPath ([IO.Path]::Combine($workspace, 'rac.toolchain.json')) -Raw | ConvertFrom-Json
        $versions = @(if ($toolchain.PSObject.Properties['versions']) { $toolchain.versions.PSObject.Properties.Name } else { $null })
        $output = @()
        $problems = @()
        foreach ($version in $versions) {
            $at = if ($versions.Count -gt 1) { "$version`: " } else { '' }
            $arguments = @('test', '--workspace', $workspace) + @(if ($version) { '--version', $version })
            $run = @(& $Rac @arguments 2>&1 | ForEach-Object { "$_" })
            if ($LASTEXITCODE -ne 0) {
                $problems += "${at}rac test exited with $LASTEXITCODE."
                $output += $run
            }
            foreach ($linter in Get-WorkspaceLinter -Target $toolchain.target) {
                $arguments = @('run', '--workspace', $workspace) + @(if ($version) { '--version', $version }) + '--' + $linter
                $lint = @(& $Rac @arguments 2>&1 | ForEach-Object { "$_" })
                if ($LASTEXITCODE -ne 0) {
                    $problems += "${at}$($linter[0..1] -join ' ') does not accept the example."
                    $output += $lint
                }
            }
        }
        $published = $false
        if ($Publish -and -not $problems.Count -and $PSCmdlet.ShouldProcess($label, 'rac publish')) {
            $run = @(& $Rac publish --workspace $workspace 2>&1 | ForEach-Object { "$_" })
            if ($LASTEXITCODE -ne 0) {
                $problems += "rac publish exited with $LASTEXITCODE."
                $output += $run
            }
            else { $published = $true }
        }
        [pscustomobject]@{
            Example   = $label
            Versions  = @($versions)
            Published = $published
            Problems  = $problems
        }
        if ($problems.Count) {
            $failures += "${label}:`n  $($problems -join "`n  ")`n  Output:`n    $(($output | Select-Object -Last 60) -join "`n    ")"
        }
    }
    if ($failures.Count) { throw "Examples that fail:`n$($failures -join "`n")" }
}

Export-ModuleMember -Function 'Find-Example', 'Test-Example'
