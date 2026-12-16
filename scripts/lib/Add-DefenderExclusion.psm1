#requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Get-WslDistributionPath {
    <#
    .SYNOPSIS
    Returns the folder of every WSL distribution registered for the current user.
    .DESCRIPTION
    Reads the Lxss registry key, where WSL records the BasePath of each distribution, so distributions
    installed from the Store, imported with wsl --import, or created by Podman or Docker Desktop are all found.
    Each object has the distribution name and its folder, which holds the ext4.vhdx disk.
    #>
    [CmdletBinding()]
    [OutputType([pscustomobject])]
    param()
    $key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Lxss'
    if (-not (Test-Path -LiteralPath $key)) { return }
    foreach ($item in Get-ChildItem -LiteralPath $key) {
        $properties = Get-ItemProperty -LiteralPath $item.PSPath
        $basePath = $properties.PSObject.Properties['BasePath']
        if (-not $basePath -or [string]::IsNullOrWhiteSpace($basePath.Value)) { continue }
        $name = $properties.PSObject.Properties['DistributionName']
        # WSL may store the path with the \\?\ prefix, which Defender does not expect.
        $path = ([string]$basePath.Value) -replace '^\\\\\?\\', ''
        [pscustomobject]@{
            Name = if ($name) { [string]$name.Value } else { $item.PSChildName }
            Path = $path
        }
    }
}

function Test-Administrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    return ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function ConvertTo-PowerShellLiteral {
    param([Parameter(Mandatory)][AllowEmptyString()][string]$Value)
    return "'" + $Value.Replace("'", "''") + "'"
}

function Invoke-ElevatedDefenderExclusion {
    <#
    .SYNOPSIS
    Runs Add-DefenderExclusion in an elevated process (Start-Process -Verb RunAs) and returns its results.
    #>
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Path = @()
    )
    $hostExe = (Get-Process -Id $PID).Path
    $resultFile = Join-Path ([IO.Path]::GetTempPath()) ("defender-exclusion-$([guid]::NewGuid().ToString('N')).clixml")
    $pathList = if ($Path.Count) { '@(' + (($Path | ForEach-Object { ConvertTo-PowerShellLiteral $_ }) -join ', ') + ')' } else { '@()' }
    $command = @(
        '$ErrorActionPreference = ''Stop'''
        'try {'
        "    Import-Module $(ConvertTo-PowerShellLiteral $PSCommandPath)"
        "    Add-DefenderExclusion -WorkspaceRoot $(ConvertTo-PowerShellLiteral $WorkspaceRoot) -Path $pathList -NoWsl -Confirm:`$false |"
        "        Export-Clixml -LiteralPath $(ConvertTo-PowerShellLiteral $resultFile)"
        '}'
        "catch { `$_ | Out-String | Set-Content -LiteralPath $(ConvertTo-PowerShellLiteral "$resultFile.err"); exit 1 }"
    ) -join "`n"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))

    try {
        try {
            $process = Start-Process -FilePath $hostExe -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
                -ArgumentList @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-EncodedCommand', $encoded)
        }
        catch {
            throw "Elevation was refused or failed: $($_.Exception.Message)"
        }
        if ($process.ExitCode -ne 0) {
            $detail = if (Test-Path -LiteralPath "$resultFile.err") { (Get-Content -LiteralPath "$resultFile.err" -Raw).Trim() } else { "exit code $($process.ExitCode)" }
            throw "The elevated process failed: $detail"
        }
        if (Test-Path -LiteralPath $resultFile) { Import-Clixml -LiteralPath $resultFile }
    }
    finally {
        Remove-Item -LiteralPath $resultFile, "$resultFile.err" -Force -ErrorAction SilentlyContinue
    }
}

function ConvertTo-ExclusionKey {
    param([Parameter(Mandatory)][string]$Path)
    return $Path.TrimEnd('\', '/').ToLowerInvariant()
}

function Add-DefenderExclusion {
    <#
    .SYNOPSIS
    Adds the workspace and the WSL distribution folders to the Microsoft Defender (MsMpEng) path exclusions.
    .DESCRIPTION
    Real-time scanning of the virtual disks of WSL distributions and of a busy source tree slows builds and
    containers. Each folder that is not yet excluded is added with Add-MpPreference; existing exclusions are
    kept. Returns one object per folder with its source and status: Added, Present, WhatIf or NotFound.
    Changing exclusions requires elevation: from a session that is not elevated, the work is rerun in an
    elevated process with Start-Process -Verb RunAs, which shows a UAC prompt. Tamper Protection or a Group Policy may still override
    local exclusions.
    .PARAMETER WorkspaceRoot
    Repository to exclude.
    .PARAMETER Path
    Further folders to exclude.
    .PARAMETER NoWsl
    Excludes only the workspace and the folders given with Path, not the WSL distributions.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([pscustomobject])]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Path = @(),
        [switch]$NoWsl
    )
    # ConfigDefender is CIM based and runs natively in PowerShell 7; without -SkipEditionCheck PowerShell 7
    # would load it through a Windows PowerShell compatibility session, which -WhatIf breaks.
    $import = @{ Name = 'ConfigDefender'; ErrorAction = 'SilentlyContinue'; Verbose = $false }
    if ($PSVersionTable.PSEdition -eq 'Core') { $import.SkipEditionCheck = $true }
    Import-Module @import
    if (-not (Get-Command -Name 'Add-MpPreference' -ErrorAction SilentlyContinue)) {
        throw 'The Defender module (ConfigDefender) is not available on this computer.'
    }
    $elevated = Test-Administrator
    if (-not $elevated -and -not $WhatIfPreference) {
        # The WSL distributions belong to the current user, so they are resolved here, before elevation:
        # an administrator account may read another HKCU.
        $paths = @($Path)
        if (-not $NoWsl) { $paths += @(Get-WslDistributionPath | ForEach-Object Path) }
        return Invoke-ElevatedDefenderExclusion -WorkspaceRoot $WorkspaceRoot -Path $paths
    }

    $targets = [Collections.Generic.List[pscustomobject]]::new()
    $targets.Add([pscustomobject]@{ Source = 'Workspace'; Path = $WorkspaceRoot })
    if (-not $NoWsl) {
        foreach ($distribution in Get-WslDistributionPath) {
            $targets.Add([pscustomobject]@{ Source = "WSL:$($distribution.Name)"; Path = $distribution.Path })
        }
    }
    foreach ($extra in $Path) { $targets.Add([pscustomobject]@{ Source = 'Path'; Path = $extra }) }

    # Without elevation Defender hides the list behind a placeholder, so nothing is known to be present.
    $existing = [Collections.Generic.HashSet[string]]::new()
    if ($elevated) {
        $current = (Get-MpPreference).ExclusionPath
        foreach ($entry in @($current)) {
            if ($entry -and $entry -notlike 'N/A:*') { [void]$existing.Add((ConvertTo-ExclusionKey $entry)) }
        }
    }

    $seen = [Collections.Generic.HashSet[string]]::new()
    foreach ($target in $targets) {
        if (-not (Test-Path -LiteralPath $target.Path -PathType Container)) {
            [pscustomobject]@{ Source = $target.Source; Path = $target.Path; Status = 'NotFound' }
            continue
        }
        $full = (Get-Item -LiteralPath $target.Path -Force).FullName.TrimEnd('\')
        $key = ConvertTo-ExclusionKey $full
        if (-not $seen.Add($key)) { continue }
        if ($existing.Contains($key)) {
            [pscustomobject]@{ Source = $target.Source; Path = $full; Status = 'Present' }
            continue
        }
        if ($PSCmdlet.ShouldProcess($full, 'Add Defender path exclusion')) {
            Add-MpPreference -ExclusionPath $full
            [pscustomobject]@{ Source = $target.Source; Path = $full; Status = 'Added' }
        }
        else {
            [pscustomobject]@{ Source = $target.Source; Path = $full; Status = 'WhatIf' }
        }
    }
}

Export-ModuleMember -Function 'Get-WslDistributionPath', 'Add-DefenderExclusion'
