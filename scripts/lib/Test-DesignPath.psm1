#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

foreach ($module in 'Test-DesignGeneration', 'Test-DesignInspection', 'Test-PayloadExchange', 'Test-ModelInterchange', 'Test-ReqifExchange') {
    Import-Module ([IO.Path]::Combine($PSScriptRoot, "$module.psm1")) -ErrorAction Stop
}

function Test-DesignPath {
    <#
    .SYNOPSIS
    Runs every check of the design path, with the rac of this repository's sources built once.
    .DESCRIPTION
    For each language: Test-DesignGeneration with the plan of the Saga fixture that targets it, and Test-DesignInspection.
    Then Test-PayloadExchange for those languages, Test-ModelInterchange and Test-ReqifExchange. Each check runs to its
    end, whatever the others gave. Returns one object per check with its problems, and throws when one has a problem.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Target = @('csharp', 'php', 'powershell', 'python', 'rust', 'typescript'),
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$PassThru
    )
    $common = @{ WorkspaceRoot = $WorkspaceRoot; Framework = $Framework; Configuration = $Configuration; NoBuild = $true; PassThru = $true }
    if (-not $NoBuild) { $null = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration }
    $checks = [Collections.Generic.List[object]]::new()
    $run = {
        param([string]$Check, [string]$Language, [scriptblock]$Body)
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $problems = @(try { & $Body | ForEach-Object { if ($_.PSObject.Properties['Problems']) { @($_.Problems) } } | Where-Object { $_ } } catch { "$_" })
        $checks.Add([pscustomobject]@{ Check = $Check; Target = $Language; Passed = -not $problems.Count; Seconds = [int]$watch.Elapsed.TotalSeconds; Problems = $problems })
    }
    foreach ($language in $Target) {
        & $run 'generation' $language { Test-DesignGeneration @common -Target $language -Plan (Get-FixturePlan -Target $language) }
        & $run 'inspection' $language { Test-DesignInspection @common -Target $language }
    }
    & $run 'payload exchange' ($Target -join ', ') { Test-PayloadExchange @common -Target $Target }
    & $run 'model interchange' '' { Test-ModelInterchange -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild }
    & $run 'reqif exchange' '' { Test-ReqifExchange @common }
    $failed = @($checks | Where-Object { -not $_.Passed })
    if ($failed.Count -and -not $PassThru) {
        throw "Some checks of the design path failed:`n$(($failed | ForEach-Object { "$($_.Check) $($_.Target): $($_.Problems -join "`n")" }) -join "`n")"
    }
    $checks
}

Export-ModuleMember -Function 'Test-DesignPath'
