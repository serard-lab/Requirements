#requires -Version 7.6
<#
.SYNOPSIS
Analyzes and tests this workspace, as rac test does in its container.
.DESCRIPTION
Analyze runs PSScriptAnalyzer on the files of the workspace, with PSScriptAnalyzerSettings.psd1. Test runs the Pester
tests of tests/, and writes their JUnit report in .rac/test-results/powershell, where rac test reads it. The script
exits with 1 when the analyzer finds a problem, or when a test does not pass.
.PARAMETER Task
Analyze, Test or both, which is the default.
#>
[CmdletBinding()]
param([ValidateSet('Analyze', 'Test')][string[]]$Task = @('Analyze', 'Test'))
$ErrorActionPreference = 'Stop'

# These exact versions, so that an older Pester of this computer is never used. Not with #requires: when that line
# loads Pester, pwsh -File exits with 0 whatever this script returns.
Import-Module Pester -RequiredVersion 6.3.0
Import-Module PSScriptAnalyzer -RequiredVersion 1.25.0

# PowerShell looks for modules here first: those of this workspace, then those of the local registry, which rac copies
# to .rac/registry before each run.
$folders = @((Join-Path $PSScriptRoot 'modules'), (Join-Path $PSScriptRoot '.rac/registry'))
$env:PSModulePath = ($folders + $env:PSModulePath) -join [IO.Path]::PathSeparator

if ('Analyze' -in $Task) {
    $settings = Join-Path $PSScriptRoot 'PSScriptAnalyzerSettings.psd1'
    # Names that begin with a dot are left out: .rac holds reports and copies, which are not sources of this workspace.
    $sources = Get-ChildItem -LiteralPath $PSScriptRoot | Where-Object Name -NotLike '.*'
    # The analyzer loads no module, so a type that a class names and a module loads, such as a C# type of a product,
    # is unknown to it. It says so as information, which is left out.
    $findings = @(foreach ($source in $sources) {
            Invoke-ScriptAnalyzer -Path $source.FullName -Recurse -Settings $settings | Where-Object Severity -NE 'Information'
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
    # Pester's own exit code is the number of failures, which Linux cuts to 8 bits: 256 failures would pass.
    $run = Invoke-Pester -Configuration $configuration
    if (-not $run -or $run.Result -ne 'Passed') { exit 1 }
}
