#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Test-Solution {
    <#
    .SYNOPSIS
    Builds the solution of a workspace, then runs its test projects whose name matches a pattern.
    .DESCRIPTION
    The test projects are the *.Tests folders of tests/, which test RaC, and of examples/*/*.CSharp/, which test the C#
    products of the examples. Returns one object per test project and framework, with the summary line of dotnet test. Throws
    with the output of every failure.
    .PARAMETER Checks
    Also runs RaC.Checks on each framework after the tests, as rac test does. It writes the trace and the test results in .rac.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string[]]$Project = @('RaC.*', '*.CSharp.Tests'),
        [string[]]$Framework = @('net10.0', 'net11.0'),
        [string]$Filter,
        [string]$Configuration = 'Release',
        [switch]$Checks
    )
    $build = @(& dotnet build ([IO.Path]::Combine($WorkspaceRoot, 'RaC.slnx')) -c $Configuration --nologo -v quiet 2>&1 | ForEach-Object { "$_" })
    if ($LASTEXITCODE -ne 0) { throw "The build failed:`n$(($build | Sort-Object -Unique) -join "`n")" }
    $examples = @(Get-ChildItem -LiteralPath ([IO.Path]::Combine($WorkspaceRoot, 'examples')) -Directory -ErrorAction SilentlyContinue)
    $projects = @(@(Get-ChildItem -LiteralPath ([IO.Path]::Combine($WorkspaceRoot, 'tests')) -Directory) + @($examples | Get-ChildItem -Directory -Filter '*.CSharp' | Get-ChildItem -Directory) |
        Where-Object { $name = $_.Name; @($Project | Where-Object { $name -like $_ }).Count -and $name -like '*.Tests' -and (Test-Path -LiteralPath ([IO.Path]::Combine($_.FullName, "$($_.Name).csproj"))) })
    if (-not $projects.Count) { throw "No test project matches '$Project'." }
    $failures = @()
    foreach ($folder in $projects) {
        foreach ($name in $Framework) {
            $arguments = @('test', $folder.FullName, '-c', $Configuration, '-f', $name, '--no-build', '--nologo') + @(if ($Filter) { '--filter', $Filter })
            $output = @(& dotnet @arguments 2>&1 | ForEach-Object { "$_" })
            $passed = $LASTEXITCODE -eq 0
            if (-not $passed) { $failures += "$($folder.Name) $($name):`n$($output -join "`n")" }
            [pscustomobject]@{ Project = $folder.Name; Framework = $name; Passed = $passed; Summary = ($output | Where-Object { $_.Trim() } | Select-Object -Last 1) }
        }
    }
    if ($Checks) {
        foreach ($name in $Framework) {
            $arguments = @('run', '--project', ([IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Checks')), '-c', $Configuration, '--no-build', '-f', $name)
            $output = @(& dotnet @arguments 2>&1 | ForEach-Object { "$_" })
            $passed = $LASTEXITCODE -eq 0
            if (-not $passed) { $failures += "RaC.Checks $($name):`n$($output -join "`n")" }
            [pscustomobject]@{ Project = 'RaC.Checks'; Framework = $name; Passed = $passed; Summary = ($output | Where-Object { $_.Trim() } | Select-Object -Last 1) }
        }
    }
    if ($failures.Count) { throw "Tests failed:`n$($failures -join "`n")" }
}

Export-ModuleMember -Function 'Test-Solution'
