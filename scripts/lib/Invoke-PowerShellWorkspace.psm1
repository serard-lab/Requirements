#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-PowerShellWorkspace {
    <#
    .SYNOPSIS
    Runs the build.ps1 of a PowerShell workspace on this computer, as rac test runs it in its container.
    .DESCRIPTION
    rac copies the local registry to the workspace's .rac/registry before each run, and build.ps1 looks for modules
    there. This function copies the repository's Registries/.powershell/feed the same way, then runs build.ps1 with pwsh
    and the installed Pester and PSScriptAnalyzer. It returns the exit code and the output of build.ps1, and throws with
    the end of the output when build.ps1 fails.
    .PARAMETER WorkspaceRoot
    The root of the repository, whose Registries/.powershell/feed holds the published modules.
    .PARAMETER Path
    The PowerShell workspace, a folder with a build.ps1.
    .PARAMETER Task
    The tasks of build.ps1, such as Analyze or Test. Defaults to those of build.ps1.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Path,
        [string[]]$Task
    )
    $workspace = (Resolve-Path -LiteralPath $Path).ProviderPath
    $build = Join-Path $workspace 'build.ps1'
    if (-not (Test-Path -LiteralPath $build -PathType Leaf)) { throw "No build.ps1 in $workspace." }
    $feed = [IO.Path]::Combine($WorkspaceRoot, 'Registries', '.powershell', 'feed')
    $registry = [IO.Path]::Combine($workspace, '.rac', 'registry')
    if (-not $PSCmdlet.ShouldProcess($workspace, "copy the local registry and run build.ps1 $($Task -join ', ')")) { return }

    if (Test-Path -LiteralPath $registry) { Remove-Item -LiteralPath $registry -Recurse -Force }
    $null = New-Item -ItemType Directory -Force -Path $registry
    if (Test-Path -LiteralPath $feed) {
        Get-ChildItem -LiteralPath $feed | Copy-Item -Destination $registry -Recurse -Force
    }

    $arguments = @('-NoProfile', '-NonInteractive', '-File', $build) + @(if ($Task) { '-Task'; $Task -join ',' })
    $output = @(& pwsh @arguments 2>&1 | ForEach-Object { "$_" })
    $exitCode = $LASTEXITCODE
    $result = [pscustomobject]@{
        Workspace = $workspace
        Task      = @($Task)
        ExitCode  = $exitCode
        Output    = $output
    }
    if ($exitCode -ne 0) {
        throw "build.ps1 of $workspace exited with $exitCode.`n$(($output | Select-Object -Last 80) -join "`n")"
    }
    $result
}

Export-ModuleMember -Function 'Invoke-PowerShellWorkspace'
