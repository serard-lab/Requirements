#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function New-Scaffold {
    <#
    .SYNOPSIS
    Writes the workspace that rac scaffold projects from a specification, with the rac of this repository's sources.
    .DESCRIPTION
    Builds the specification project and src/RaC.Cli, unless -NoBuild is given, then runs rac scaffold. The rac that
    scripts/Initialize-Rac.ps1 installs is not used, so that a change to a template pack shows at once. Returns the
    folder written and what rac printed. Throws when rac scaffold fails.
    .PARAMETER Spec
    The specification's project, such as examples/Result/Result.Rac/Result.Rac.csproj, or its folder.
    .PARAMETER Target
    The language, such as rust, or all.
    .PARAMETER Out
    The folder to write. It must not exist unless -Force is given, which deletes it first.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory)][string]$Spec,
        [Parameter(Mandatory)][string]$Target,
        [Parameter(Mandatory)][string]$Out,
        [string[]]$ProfileName,
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$Force
    )
    $project = (Resolve-Path -LiteralPath $Spec).ProviderPath
    if (Test-Path -LiteralPath $project -PathType Container) {
        $found = @(Get-ChildItem -LiteralPath $project -Filter '*.csproj')
        if ($found.Count -ne 1) { throw "$project holds $($found.Count) projects instead of one." }
        $project = $found[0].FullName
    }
    # Relative to the location of PowerShell, as the specification is, and not to the directory of the process.
    $folder = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
    if ((Test-Path -LiteralPath $folder) -and -not $Force) { throw "$folder exists. Give -Force to write it again." }
    $cli = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Cli')
    if (-not $PSCmdlet.ShouldProcess($folder, "Scaffold $Target from $project")) { return }
    if (-not $NoBuild) {
        foreach ($built in $cli, $project) {
            $log = @(& dotnet build $built -c $Configuration -f $Framework -nologo -v q 2>&1 | ForEach-Object { "$_" })
            if ($LASTEXITCODE -ne 0) { throw "dotnet build $built failed:`n$($log -join "`n")" }
        }
    }
    if (Test-Path -LiteralPath $folder) { Remove-Item -LiteralPath $folder -Recurse -Force }
    $rac = [IO.Path]::Combine($cli, 'bin', $Configuration, $Framework, 'rac.dll')
    $arguments = @('scaffold', '--spec', $project, '--target', $Target, '--out', $folder, '--configuration', $Configuration, '--framework', $Framework)
    foreach ($name in $ProfileName) { $arguments += @('--profile', $name) }
    $output = @(& dotnet $rac @arguments 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) { throw "rac scaffold exited with ${LASTEXITCODE}:`n$($output -join "`n")" }
    [pscustomobject]@{ Spec = $project; Target = $Target; Folder = $folder; Output = $output }
}

Export-ModuleMember -Function 'New-Scaffold'
