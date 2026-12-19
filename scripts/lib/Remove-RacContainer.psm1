#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ContainerEngine.psm1') -ErrorAction Stop

# The containers that rac runs carry this label (ContainerEngine.Label in RaC.Toolchain).
$script:Label = 'label=io.rac.run=1'

function Get-RacContainer {
    <#
    .SYNOPSIS
    Returns the containers that rac runs, stopped ones included: one object each, with its ID, name, creation time and status.
    .PARAMETER Engine
    Engine name returned by Resolve-ContainerEngine.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Engine)
    $lines = Invoke-ContainerEngine $Engine @('ps', '--all', '--no-trunc', '--filter', $script:Label,
        '--format', '{{.ID}}|{{.Names}}|{{.CreatedAt}}|{{.Status}}')
    foreach ($line in @($lines | Where-Object { $_ })) {
        $id, $name, $created, $status = $line -split '\|', 4
        [pscustomobject]@{ Id = $id; Name = $name; Created = $created; Status = $status }
    }
}

function Remove-RacContainer {
    <#
    .SYNOPSIS
    Removes containers that rac runs, running or not, with their anonymous volumes, and returns them.
    .DESCRIPTION
    Named volumes, such as the build that rac keeps, stay. A container left behind holds its build volume: the next
    server that uses it waits for it, then builds from the start in its own container.
    .PARAMETER WorkspaceRoot
    Folder whose .container.yaml names the engine.
    .PARAMETER Name
    Names or IDs of the containers, or their beginnings. Each must match exactly one container that rac runs.
    .PARAMETER All
    Removes every container that rac runs, those of a server still in use included.
    .PARAMETER Engine
    Container engine. auto takes the one that Resolve-ContainerEngine finds.
    #>
    [CmdletBinding(SupportsShouldProcess, DefaultParameterSetName = 'Name')]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [Parameter(Mandatory, ParameterSetName = 'Name')][ValidateNotNullOrEmpty()][string[]]$Name,
        [Parameter(Mandatory, ParameterSetName = 'All')][switch]$All,
        [ValidateSet('auto', 'podman', 'docker')][string]$Engine = 'auto'
    )
    $engineName = Resolve-ContainerEngine -Engine $Engine -WorkspaceRoot $WorkspaceRoot
    $containers = @(Get-RacContainer -Engine $engineName)
    $chosen = if ($All) { $containers } else {
        foreach ($value in $Name) {
            $found = @($containers | Where-Object { $_.Name.StartsWith($value, [StringComparison]::Ordinal) -or $_.Id.StartsWith($value, [StringComparison]::Ordinal) })
            if ($found.Count -eq 0) { throw "No container that rac runs is named $value or has that ID." }
            if ($found.Count -gt 1) { throw "$value matches several containers that rac runs: $(($found.Name) -join ', ')." }
            $found[0]
        }
    }
    foreach ($container in @($chosen | Sort-Object Id -Unique)) {
        if ($PSCmdlet.ShouldProcess("$($container.Name) ($($container.Status))", 'Remove the container and its anonymous volumes')) {
            Invoke-ContainerEngine $engineName @('rm', '--force', '--volumes', $container.Id) | Out-Null
            $container
        }
    }
}

Export-ModuleMember -Function 'Get-RacContainer', 'Remove-RacContainer'
