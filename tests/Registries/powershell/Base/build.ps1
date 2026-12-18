#requires -Version 7.6
<#
.SYNOPSIS
Analyzes and tests this workspace.
.PARAMETER Task
Analyze, Test or both, which is the default.
#>
[CmdletBinding()]
param([ValidateSet('Analyze', 'Test')][string[]]$Task = @('Analyze', 'Test'))
$ErrorActionPreference = 'Stop'

# Not with #requires: when that line loads Pester 6.3.0, pwsh -File exits with 0 whatever this script returns.
Import-Module Pester -RequiredVersion 6.3.0
Import-Module PSScriptAnalyzer -RequiredVersion 1.25.0

# PowerShell looks for modules here, in this order: this workspace's own, then the local registry, which rac copies to
# .rac/registry before each run.
$folders = @((Join-Path $PSScriptRoot 'modules'), (Join-Path $PSScriptRoot '.rac/registry'))
$env:PSModulePath = ($folders + $env:PSModulePath) -join [IO.Path]::PathSeparator

if ('Analyze' -in $Task) {
    # .rac holds reports and copies, which are not sources of this workspace.
    $findings = @(Get-ChildItem -LiteralPath $PSScriptRoot | Where-Object Name -NotLike '.*' | ForEach-Object {
            Invoke-ScriptAnalyzer -Path $_.FullName -Recurse -Settings (Join-Path $PSScriptRoot 'PSScriptAnalyzerSettings.psd1')
        })
    $findings | Format-Table -AutoSize -Wrap | Out-Host
    if ($findings.Count) { exit 1 }
}
if ('Test' -in $Task) {
    $results = New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot '.rac/test-results/powershell')
    $configuration = New-PesterConfiguration
    $configuration.Run.Path = Join-Path $PSScriptRoot 'tests'
    $configuration.Run.PassThru = $true
    $configuration.Output.Verbosity = 'Detailed'
    $configuration.TestResult.Enabled = $true
    $configuration.TestResult.OutputFormat = 'JUnitXml'
    $configuration.TestResult.OutputPath = Join-Path $results.FullName 'junit.xml'
    # Pester exits with the number of failures, which Linux cuts to 8 bits, so 256 failures would count as a success.
    $run = Invoke-Pester -Configuration $configuration
    if (-not $run -or $run.Result -ne 'Passed') { exit 1 }
}
