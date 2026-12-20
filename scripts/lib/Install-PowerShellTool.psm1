#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-PowerShellToolVersion {
    <#
    .SYNOPSIS
    Returns the modules that the PowerShell pack's workspaces import, each with the exact versions that its versions pin.
    .DESCRIPTION
    Reads src/RaC.Templates.PowerShell/PowerShellPack.cs, where each PowerShellVersion names its Pester and its
    PSScriptAnalyzer. The toolchain images install those versions, and build.ps1 imports them exactly, so a run on this
    computer needs the same ones. Returns one object per module and version.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$WorkspaceRoot)
    $pack = [IO.Path]::Combine($WorkspaceRoot, 'src', 'RaC.Templates.PowerShell', 'PowerShellPack.cs')
    if (-not (Test-Path -LiteralPath $pack -PathType Leaf)) { throw "The PowerShell pack is not at $pack." }
    $source = Get-Content -LiteralPath $pack -Raw
    $modules = [ordered]@{ Pester = 'Pester'; PSScriptAnalyzer = 'ScriptAnalyzer' }
    foreach ($module in $modules.Keys) {
        $versions = @([regex]::Matches($source, "\b$($modules[$module]): ""([0-9.]+)""") | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        if (-not $versions.Count) { throw "PowerShellPack.cs names no version of $module." }
        foreach ($version in $versions) { [pscustomobject]@{ Name = $module; Version = $version } }
    }
}

function Install-PowerShellTool {
    <#
    .SYNOPSIS
    Installs, for the current user, the versions of Pester and PSScriptAnalyzer that the PowerShell pack pins.
    .DESCRIPTION
    build.ps1 imports both modules at exact versions, which Get-PowerShellToolVersion reads from the pack. A version
    that this computer already has is left alone. The others come from the PowerShell Gallery through
    Install-PSResource. Returns one object per module and version, whose Installed is true when this call installed it.
    .PARAMETER Name
    Only these modules, such as PSScriptAnalyzer. Defaults to both.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [ValidateSet('Pester', 'PSScriptAnalyzer')][string[]]$Name
    )
    foreach ($tool in Get-PowerShellToolVersion -WorkspaceRoot $WorkspaceRoot) {
        if ($Name -and $tool.Name -notin $Name) { continue }
        $present = @(Get-Module -ListAvailable -Name $tool.Name | Where-Object { $_.Version -eq [version]$tool.Version })
        $installed = $false
        if (-not $present.Count -and $PSCmdlet.ShouldProcess("$($tool.Name) $($tool.Version)", 'Install for the current user')) {
            Install-PSResource -Name $tool.Name -Version "[$($tool.Version)]" -Repository PSGallery -Scope CurrentUser -TrustRepository -Quiet
            $installed = $true
        }
        $module = Get-Module -ListAvailable -Name $tool.Name | Where-Object { $_.Version -eq [version]$tool.Version } | Select-Object -First 1
        [pscustomobject]@{
            Name      = $tool.Name
            Version   = $tool.Version
            Installed = $installed
            Path      = if ($module) { $module.ModuleBase } else { $null }
        }
    }
}

Export-ModuleMember -Function 'Get-PowerShellToolVersion', 'Install-PowerShellTool'
